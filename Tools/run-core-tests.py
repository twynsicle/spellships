"""Run EditMode tests without the Unity Editor.

The third and last of the three ways to test this project, covering the case the other two
miss:

  * `Tools/run-tests.ps1` — full suite, but needs the Editor CLOSED (batchmode takes the
    project lock).
  * `python Tools/editor.py test` — named fixtures or the full suite, needs the Editor OPEN,
    idle and reachable.
  * this — needs neither, but only runs tests whose subject is pure logic.

That last limitation is not much of one here, because CLAUDE.md already requires non-trivial
logic to live in `Spellships.Core` with no scene, MonoBehaviour or network dependency, and to
carry EditMode tests. Those are exactly the tests this can run.

**You must name the fixtures.** This deliberately refuses to run everything, because a
whole-suite result from here would be misleading rather than merely incomplete:

  * `[TestCase]` methods are skipped — binding their arguments is NUnit's job.
  * Anything depending on an assembly mono can't resolve from `Library/ScriptAssemblies`
    (Newtonsoft.Json, for one) fails at type-load with an error that reads like a test
    failure but isn't.
  * **Anything calling into Unity's NATIVE runtime fails**, even though it looks like pure
    maths. `Vector3` and `Vector2Int` are managed structs and work fine; `Quaternion.Euler`
    is an extern into the engine and there is no engine here. The giveaway is a failure
    message with no metadata at all — `assembly:<unknown assembly> type:<unknown type>
    member:(null)` — rather than an NUnit assertion message.
  * Anything touching the Editor API, instantiating a GameObject, or written as a
    `[UnityTest]` coroutine cannot work here at all, and sweeping the whole assembly tends
    to take mono down with it.

So this answers "do these specific pure-logic tests still pass", nothing wider. A FAIL means
"look at it", not "the code is broken" — check the test isn't of one of the kinds above
first, and read the failure message: an assertion message is a real failure, a bare
type-resolution error is this runner hitting its limit. When the Editor answers, prefer
`Tools/editor.py test`; this exists for when it does not.

Compiles with the Roslyn Unity ships and runs under the mono Unity ships, so there are no
external toolchain requirements.

Usage::

    python Tools/run-core-tests.py ArcMathTests
    python Tools/run-core-tests.py ArcMathTests SeatPlannerTests
    python Tools/run-core-tests.py NewThingTests --add Assets/Scripts/Core/NewThing.cs \
        --add Assets/Tests/EditMode/NewThingTests.cs      # files the Editor has not seen yet
"""

import glob
import io
import os
import re
import subprocess
import sys
import tempfile

from _unity_install import ROOT, unity_data_dir

BACKSLASH = chr(92)
UNITY = unity_data_dir()
DOTNET = UNITY + "/NetCoreRuntime/dotnet.exe"
CSC = UNITY + "/DotNetSdkRoslyn/csc.dll"
MONO = UNITY + "/MonoBleedingEdge/bin/mono.exe"
CSPROJ = "Spellships.EditMode.Tests.csproj"

RUNNER = '''
using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;

public static class StandaloneRunner
{
    public static int Main(string[] args)
    {
        int passed = 0, failed = 0, skipped = 0;
        var wanted = new System.Collections.Generic.HashSet<string>(args);
        foreach (var type in Assembly.GetExecutingAssembly().GetTypes()
                     .Where(t => wanted.Count == 0 || wanted.Contains(t.Name))
                     .OrderBy(t => t.Name))
        {
            var tests = type.GetMethods(BindingFlags.Public | BindingFlags.Instance)
                .Where(m => m.GetCustomAttributes(typeof(TestAttribute), true).Any()
                            || m.GetCustomAttributes(typeof(TestCaseAttribute), true).Any())
                .OrderBy(m => m.Name).ToArray();
            if (tests.Length == 0) continue;
            object instance;
            try { instance = Activator.CreateInstance(type); }
            catch (Exception e)
            { Console.WriteLine("SKIP  " + type.Name + " :: " + e.Message); skipped += tests.Length; continue; }
            foreach (var m in tests)
            {
                // Parameterised [TestCase] methods need NUnit's own argument binding; invoking
                // them with no arguments throws before the test body ever runs, which would
                // read as a failure of the code under test rather than of this runner.
                if (m.GetParameters().Length > 0)
                { Console.WriteLine("SKIP  " + type.Name + "." + m.Name + " :: parameterised, needs the real NUnit runner"); skipped++; continue; }
                try { m.Invoke(instance, null); Console.WriteLine("PASS  " + type.Name + "." + m.Name); passed++; }
                catch (TargetInvocationException e)
                { Console.WriteLine("FAIL  " + type.Name + "." + m.Name + " :: " + Flatten(e.InnerException)); failed++; }
                catch (Exception e)
                { Console.WriteLine("FAIL  " + type.Name + "." + m.Name + " :: " + Flatten(e)); failed++; }
            }
        }
        Console.WriteLine("passed=" + passed + " failed=" + failed + " skipped=" + skipped);
        return failed == 0 ? 0 : 1;
    }

    private static string Flatten(Exception e)
    {
        var s = e == null ? "(null)" : e.Message.Replace("\\r", " ").Replace("\\n", " ");
        return s.Length > 240 ? s.Substring(0, 240) + " ..." : s;
    }
}
'''


def main():
    # `--add PATH` compiles a source file the Editor has not yet listed in a .csproj — a
    # brand-new test, or the brand-new Core class it exercises, which the stale dll under
    # Library/ScriptAssemblies cannot supply. Same gap, same remedy as compile-check.py.
    fixtures, extra = [], []
    args = sys.argv[1:]
    while args:
        arg = args.pop(0)
        if arg == "--add":
            if not args:
                print("--add needs a path")
                return 2
            extra.append(args.pop(0).replace(BACKSLASH, "/"))
        else:
            fixtures.append(arg)

    if not fixtures:
        print(__doc__.strip().splitlines()[0])
        print("\nName at least one test fixture, e.g.:")
        print("    python Tools/run-core-tests.py ArcMathTests")
        # Plain ASCII: this goes to a Windows console that mangles anything else.
        print("\nRunning everything from here is refused on purpose - see this file's "
              "docstring for why the result would mislead.")
        return 2

    for tool in (CSC, MONO):
        if not os.path.exists(tool):
            print("not found: %s" % tool)
            return 2

    # The .csproj, its sources and Library/ are all relative to the repo root.
    extra = [os.path.relpath(os.path.abspath(p), ROOT).replace(BACKSLASH, "/") for p in extra]
    os.chdir(ROOT)

    text = io.open(CSPROJ, encoding="utf-8-sig").read()
    refs = re.findall(r"<HintPath>(.*?)</HintPath>", text)
    sources = [s.replace(BACKSLASH, "/")
               for s in re.findall(r'<Compile Include="(.*?)"', text)]
    # The csproj is as old as the Editor's last refresh: a file deleted or moved since (a
    # branch switch does both) is still listed, and one missing source stops the compiler.
    sources = [s for s in sources if os.path.exists(s)]
    sources += [s for s in extra if s not in sources]
    for dll in sorted(glob.glob(os.path.join("Library", "ScriptAssemblies", "*.dll"))):
        if os.path.basename(dll) != "Spellships.EditMode.Tests.dll":
            refs.append(dll)

    with tempfile.TemporaryDirectory() as work:
        runner = os.path.join(work, "StandaloneRunner.cs")
        io.open(runner, "w", encoding="utf-8").write(RUNNER)
        # The exe's file name is its assembly identity. Keeping the test assembly's own name
        # means an `InternalsVisibleTo("Spellships.EditMode.Tests")` grant still applies; under
        # any other name a test that reaches an internal member fails to compile and takes
        # every fixture down with it.
        exe = os.path.join(work, "Spellships.EditMode.Tests.exe")
        rsp = os.path.join(work, "tests.rsp")
        with io.open(rsp, "w", encoding="utf-8") as f:
            f.write("-target:exe\n-nologo\n-nostdlib+\n-langversion:9.0\n")
            f.write("-main:StandaloneRunner\n")
            f.write("-out:%s\n" % exe.replace(BACKSLASH, "/"))
            for r in refs:
                f.write('-r:"%s"\n' % r.replace(BACKSLASH, "/"))
            for s in sources + [runner]:
                f.write('"%s"\n' % s.replace(BACKSLASH, "/"))

        built = subprocess.run([DOTNET, CSC, "@" + rsp], capture_output=True, text=True)
        out = (built.stdout or "") + (built.stderr or "")
        errors = [ln for ln in out.splitlines() if ": error " in ln]
        # A fault with no source position (a missing reference, a bad switch) is reported as a
        # bare "error CS....": nothing is built, and without this the run goes on to mono.
        if not errors and not os.path.exists(exe):
            errors = [ln for ln in out.splitlines() if ln.strip()] or ["the compiler produced no assembly"]
        if errors:
            print("COMPILE FAILED")
            for e in errors[:15]:
                print("  " + e)
            return 2

        # Point mono at the reference DIRECTORIES rather than copying the dlls beside the
        # exe. Copying works until enough of the engine gets pulled in, at which point mono
        # loads a duplicate UnityEngine.CoreModule and aborts with "out of sync library" —
        # which reads as a broken mono install and is really just two copies of one assembly.
        env = dict(os.environ)
        search = []
        for r in refs:
            d = os.path.dirname(os.path.abspath(r))
            if d not in search:
                search.append(d)
        env["MONO_PATH"] = os.pathsep.join(search)

        run = subprocess.run([MONO, exe] + fixtures, capture_output=True, text=True,
                             cwd=work, env=env)
        print(run.stdout.strip())
        if run.stderr.strip():
            print("stderr:", run.stderr.strip()[:1000])
        return run.returncode


if __name__ == "__main__":
    sys.exit(main())
