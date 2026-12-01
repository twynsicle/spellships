#!/usr/bin/env python3
"""One call per Unity Editor action, against the Editor that has this project open.

    python Tools/editor.py status
    python Tools/editor.py refresh
    python Tools/editor.py test <Fixture> [<Fixture> ...] [--playmode] [--no-refresh]
    python Tools/editor.py test --all editmode|playmode
    python Tools/editor.py menu "Spellships/..." [--expect-log TEXT] [--expect-file PATH] [--cap SECONDS]
    python Tools/editor.py eval <file.cs> [--timeout SECONDS]
    python Tools/editor.py delete <Assets/...> [<Assets/...> ...]
    python Tools/editor.py set <target> <field> <value> [--component TYPE]

Every action first checks that the Editor is idle in Edit mode with no unsaved scene and no open
prefab stage, and refuses otherwise: a recompile in Play mode reloads every script under the
player, and a dirty scene or prefab stage raises a modal dialog on the next reload that blocks
the Editor until a person answers it. Every wait is capped; when a cap expires the script lists
the Editor's windows from outside it, since a blocked Editor cannot report its own dialog.

Exit codes: 0 done; 1 the action failed (compile errors, failing tests, a missing artefact);
2 bad usage; 3 refused, nothing was run; 4 a wait expired.
"""

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import tempfile
import time

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
EDIT_RESULTS = os.path.join(ROOT, "Tools", "results", "editmode-editor.txt")
PLAY_RESULTS = os.path.join(ROOT, "Tools", "results", "playmode-editor.txt")
ASYNC_TEST_STATUS = os.path.join(ROOT, "Temp", "pipeline_test_status.json")
MODAL_CHECK = os.path.join(ROOT, "Tools", "unity-modal-check.ps1")

OK, FAILED, USAGE, REFUSED, EXPIRED = 0, 1, 2, 3, 4

# Reports each unsaved scene and any open prefab stage. A clean prefab stage is reported too:
# a domain reload with one open is how a prefab loses hand-placed content on disk.
STATE_CS = """
var sb = new System.Text.StringBuilder();
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
{
    var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
    if (s.isDirty) sb.Append("unsaved scene " + (s.path == "" ? "<untitled>" : s.path) + "; ");
}
var stage = UnityEditor.SceneManagement.PrefabStageUtility.GetCurrentPrefabStage();
if (stage != null) sb.Append("open prefab stage " + stage.assetPath + "; ");
return sb.ToString();
"""

# Setting a field changes the object in memory; the file on disk changes only on a save.
SAVE_CS = """
UnityEditor.AssetDatabase.SaveAssets();
for (int i = 0; i < UnityEngine.SceneManagement.SceneManager.sceneCount; i++)
{
    var s = UnityEngine.SceneManagement.SceneManager.GetSceneAt(i);
    if (s.isLoaded && s.isDirty && s.path != "") UnityEditor.SceneManagement.EditorSceneManager.SaveScene(s);
}
return "saved";
"""


def unity_exe():
    found = shutil.which("unity")
    if found:
        return found
    local = os.path.join(os.environ.get("LOCALAPPDATA", ""), "Unity", "bin", "unity.exe")
    if os.path.exists(local):
        return local
    sys.exit("editor.py: the unity CLI is not on PATH")


def run(args, timeout):
    """Runs the unity CLI against this project's Editor. Returns (stdout, timed_out)."""
    # Several Editors can be connected at once (another project open beside this one). The CLI
    # picks its target from this variable, so a call can never land in the other project.
    env = dict(os.environ, UNITY_PROJECT_PATH=ROOT)
    try:
        done = subprocess.run([unity_exe()] + args, cwd=ROOT, env=env, capture_output=True, text=True,
                              encoding="utf-8", errors="replace", timeout=timeout)
        return (done.stdout or "") + (done.stderr or ""), False
    except subprocess.TimeoutExpired as e:
        partial = e.stdout.decode("utf-8", "replace") if isinstance(e.stdout, bytes) else (e.stdout or "")
        return partial, True


NOTHING = object()

# What the CLI prints when no Editor with the Pipeline package has this project open.
UNREACHABLE = re.compile(r"EDITOR_NOT_RUNNING|No Unity Editor|no reachable Editor|No (running|connected) Editor", re.I)


def parse(text):
    """The CLI's JSON value, or NOTHING. A command's result can be an object, a list, a string
    or null, and the output can carry stray lines around an object."""
    try:
        return json.loads(text)
    except ValueError:
        pass
    start, end = text.find("{"), text.rfind("}")
    if start < 0 or end <= start:
        return NOTHING
    try:
        return json.loads(text[start:end + 1])
    except ValueError:
        return NOTHING


def cmd(name, params=(), timeout=60):
    """One Pipeline command, named as "group name". Returns (ok, result, raw); result is the
    command's own JSON value. A failure comes back as an envelope with success false."""
    raw, timed_out = run(["cmd"] + name.split() + list(params) + ["--result-only"], timeout)
    data = parse(raw)
    if timed_out or data is NOTHING:
        return False, None, raw
    if isinstance(data, dict) and data.get("success") is False:
        return False, data, raw
    return True, data, raw


def short(text, limit=300):
    text = " ".join(str(text).split())
    return text if len(text) <= limit else text[:limit - 3] + "..."


def error_text(data, raw):
    if isinstance(data, dict):
        errors = data.get("errors") or []
        if errors:
            return short("; ".join(str(e.get("message", e)) if isinstance(e, dict) else str(e) for e in errors))
        for key in ("error", "message"):
            if data.get(key):
                return short(data[key])
    return short(raw) or "no output"


def editor_state():
    """'idle', 'play', 'busy' or 'unreachable'. The status call can print nothing while the
    Editor is compiling or reloading, so an empty answer reads as busy, not as gone."""
    ok, data, raw = cmd("editor status", timeout=30)
    if not ok or not isinstance(data, dict) or "playMode" not in data:
        return "unreachable" if UNREACHABLE.search(raw) else "busy"
    if data.get("playMode") != "stopped":
        return "play"
    if data.get("compiling") or data.get("domainReloadInProgress") or data.get("status") != "ready":
        return "busy"
    return "idle"


def modal_check():
    try:
        done = subprocess.run(["powershell", "-NoProfile", "-ExecutionPolicy", "Bypass", "-File", MODAL_CHECK,
                               "-ProjectPath", ROOT],
                              cwd=ROOT, capture_output=True, text=True, timeout=30)
        lines = [line for line in (done.stdout or "").splitlines() if line.strip()]
        print("Editor windows (exit %d; 2 means a dialog is up):" % done.returncode)
        for line in lines[:6]:
            print("  " + line)
    except (OSError, subprocess.TimeoutExpired) as e:
        print("could not list the Editor's windows: %s" % e)


def wait_idle(cap, what, through_play=False):
    """Waits for the Editor to finish compiling and reloading. Exits 4 when the cap expires.
    through_play is for work that enters Play mode itself and leaves it when it is done."""
    deadline = time.time() + cap
    while True:
        state = editor_state()
        if state == "idle":
            return
        if state == "play" and not through_play:
            print("%s: the Editor is in Play mode" % what)
            sys.exit(REFUSED)
        if time.time() >= deadline:
            print("%s: the Editor was still %s after %d s. Do not wait again; report this." % (what, state, cap))
            modal_check()
            sys.exit(EXPIRED)
        time.sleep(2)


def eval_source(source, timeout=60):
    """Runs C# text in the Editor. Returns (ok, value, data, raw)."""
    handle, path = tempfile.mkstemp(suffix=".cs", prefix="editor_py_")
    try:
        with os.fdopen(handle, "w", encoding="utf-8") as f:
            f.write(source)
        ok, data, raw = cmd("script eval", ["--file", path, "--timeout", str(timeout)], timeout + 20)
    finally:
        os.remove(path)
    # A successful eval's result is the value the code returned.
    return ok, (data if ok else None), data, raw


def preflight(what):
    """Refuses unless the Editor is idle in Edit mode with nothing unsaved."""
    state = editor_state()
    if state == "busy":
        wait_idle(60, what)
    elif state != "idle":
        reason = "is in Play mode" if state == "play" else "is not reachable"
        print("%s refused: the Editor %s. Nothing was run." % (what, reason))
        sys.exit(REFUSED)
    ok, value, data, raw = eval_source(STATE_CS)
    if not ok:
        print("%s refused: could not read the Editor's scene state (%s). Nothing was run." % (what, error_text(data, raw)))
        sys.exit(REFUSED)
    if value:
        print("%s refused: %s Save it through the Editor (or ask the user) first. Nothing was run." % (what, value.strip()))
        sys.exit(REFUSED)


def do_status(_):
    state = editor_state()
    if state != "idle":
        print({"play": "Play mode", "busy": "busy (compiling, importing or reloading)",
               "unreachable": "no reachable Editor"}[state])
        return REFUSED
    ok, value, data, raw = eval_source(STATE_CS)
    if not ok:
        print("idle in Edit mode; scene state unreadable: %s" % error_text(data, raw))
        return FAILED
    print("idle in Edit mode; %s" % (value.strip() if value else "no unsaved scene, no prefab stage"))
    return OK


def refresh(what="refresh"):
    """Imports changed assets, recompiles and waits out the reload. Returns True on a clean compile."""
    started = time.time()
    raw, timed_out = run(["recompile", "--json", "--timeout", "150"], 180)
    data = parse(raw)
    data = data if isinstance(data, dict) else {}
    body = data.get("data") or {}
    wait_idle(120, what)
    took = time.time() - started
    errors = body.get("errors") or data.get("errors") or []
    if timed_out or body.get("failed") or body.get("compilationFailed") or errors or not body:
        print("%s: compile FAILED after %.0f s" % (what, took))
        for e in errors[:10]:
            print("  " + short(json.dumps(e) if isinstance(e, dict) else e))
        if not errors:
            print("  " + short(raw))
        return False
    print("%s: ok, %s, %d warnings, %.0f s" % (what, body.get("status", "compiled"), len(body.get("warnings") or []), took))
    return True


def do_refresh(_):
    preflight("refresh")
    return OK if refresh() else FAILED


def pick(d, *names):
    """Reads a key whose capitalisation differs between the CLI's reply and its status file."""
    lowered = {k.lower(): v for k, v in d.items()} if isinstance(d, dict) else {}
    for name in names:
        if name.lower() in lowered:
            return lowered[name.lower()]
    return None


def report_tests(label, data):
    """Prints one summary line and each failure. Returns True when tests ran and none failed.
    A blocking run returns the list of per-test results; a status file adds its own summary."""
    results = data if isinstance(data, list) else (pick(data, "results") or [])
    summary = pick(data, "summary") if isinstance(data, dict) else None
    if summary is None:
        count = lambda status: sum(1 for r in results if pick(r, "status") == status)
        summary = {"total": len(results), "passed": count("Passed"), "failed": count("Failed"),
                   "skipped": count("Skipped")}
    total, failed = pick(summary, "total") or 0, pick(summary, "failed") or 0
    if total == 0:
        print("%s: selected 0 tests. The name matched nothing; this is not a pass." % label)
        return False
    duration = pick(data, "duration") if isinstance(data, dict) else sum(pick(r, "duration") or 0 for r in results)
    print("%s: %d passed, %d failed, %d skipped (%.1f s)" % (
        label, pick(summary, "passed") or 0, failed, pick(summary, "skipped") or 0, duration or 0))
    shown = 0
    for r in results:
        if pick(r, "status") == "Failed" and shown < 10:
            print("  FAIL %s :: %s" % (pick(r, "fullname"), short(pick(r, "message") or "", 240)))
            shown += 1
    return failed == 0


def fixture_filter(name):
    # The filter is a case-insensitive substring of the full test name. Dots on both sides keep
    # "FooTests" from also selecting "BigFooTests" and "FooTestsExtra".
    return name if "." in name else ".%s." % name


def run_fixture_editmode(name):
    ok, data, raw = cmd("test run", ["--mode", "editor", "--filter-type", "TestName",
                                     "--filter", fixture_filter(name), "--timeout", "150"], 180)
    if not ok and "tests matched" in raw:
        return report_tests(name, [])
    if not ok:
        print("%s: the run did not report (%s)" % (name, error_text(data, raw)))
        return False
    return report_tests(name, data)


def run_fixture_playmode(name, cap):
    # Entering Play mode reloads the domain and cuts the CLI's connection, so the run is started
    # without waiting and its status file is polled from the shell.
    started = time.time()
    ok, data, raw = cmd("test run", ["--mode", "playmode", "--filter-type", "TestName",
                                     "--filter", fixture_filter(name), "--async-tests", "true"], 60)
    if not ok and "tests matched" in raw:
        return report_tests(name, [])
    if not ok:
        print("%s: the run did not start (%s)" % (name, error_text(data, raw)))
        return False
    deadline = started + cap
    while time.time() < deadline:
        time.sleep(3)
        try:
            if os.path.getmtime(ASYNC_TEST_STATUS) < started:
                continue
            with open(ASYNC_TEST_STATUS, encoding="utf-8") as f:
                status = json.load(f)
        except (OSError, ValueError):
            continue
        if pick(status, "status") == "completed":
            wait_idle(90, name, through_play=True)
            return report_tests(name, status)
    print("%s: no result after %d s. Do not wait again; report this." % (name, cap))
    modal_check()
    sys.exit(EXPIRED)


def run_whole_mode(mode, cap):
    path = EDIT_RESULTS if mode == "editmode" else PLAY_RESULTS
    item = "Spellships/Run %s Tests (write results file)" % ("EditMode" if mode == "editmode" else "PlayMode")
    started = time.time()
    ok, data, raw = cmd("editor invoke_menu", ["--path", item], 60)
    if not ok:
        print("%s suite: the menu item did not run (%s)" % (mode, error_text(data, raw)))
        return False
    deadline = started + cap
    while time.time() < deadline:
        time.sleep(3)
        try:
            if os.path.getmtime(path) < started:
                continue
            with open(path, encoding="utf-8") as f:
                lines = f.read().splitlines()
        except OSError:
            continue
        # A lone "started" line is a run in flight; the "passed=" line marks the end.
        summary = next((line for line in lines if line.startswith("passed=")), None)
        if summary is None:
            continue
        if mode == "playmode":
            wait_idle(90, mode + " suite", through_play=True)
        print("%s suite: %s" % (mode, summary))
        failures = [line for line in lines if line.startswith("FAIL:")]
        for line in failures[:10]:
            print("  " + short(line, 320))
        if len(failures) > 10:
            print("  ... %d more in %s" % (len(failures) - 10, os.path.relpath(path, ROOT)))
        for line in lines:
            if line.startswith("duration="):
                print("  " + line)
        return "failed=0" in summary.split()
    print("%s suite: no result after %d s. Do not wait again; report this." % (mode, cap))
    modal_check()
    sys.exit(EXPIRED)


def do_test(args):
    if bool(args.all) == bool(args.fixtures):
        print("test: name one or more fixtures, or pass --all editmode|playmode")
        return USAGE
    preflight("test")
    # A run straight after an edit otherwise uses the assemblies from before the edit and
    # reports the previous result.
    if not args.no_refresh and not refresh("test: refresh"):
        return FAILED
    if args.all:
        return OK if run_whole_mode(args.all, args.cap or (150 if args.all == "editmode" else 600)) else FAILED
    passed = True
    for name in args.fixtures:
        if args.playmode:
            passed = run_fixture_playmode(name, args.cap or 300) and passed
        else:
            passed = run_fixture_editmode(name) and passed
    return OK if passed else FAILED


def console_cursor():
    ok, data, _ = cmd("console status", timeout=30)
    return data.get("cursor") if ok and isinstance(data, dict) else None


def console_since(cursor):
    if cursor is None:
        return []
    ok, data, _ = cmd("console get", ["--since", str(cursor), "--tail", "500"], 30)
    return (data.get("entries") or []) if ok and isinstance(data, dict) else []


def do_menu(args):
    preflight("menu")
    cursor = console_cursor()
    started = time.time()
    # The Editor answers a menu call only once the item's method returns, which for a player
    # build is many minutes; the call's own timeout is the cap, not the tool's 60 s default.
    ok, data, raw = cmd("editor invoke_menu", ["--path", args.path, "--timeout", str(args.cap)], args.cap + 20)
    # The call returning proves the item was invoked, not that its method finished or succeeded.
    # An item may also do its work after returning (on the Editor's update loop, or in a Play
    # session it starts), so an expected file is waited for before the Editor is asked if it is idle.
    target = None
    if args.expect_file:
        target = args.expect_file if os.path.isabs(args.expect_file) else os.path.join(ROOT, args.expect_file)
        deadline = started + args.cap
        while ok and time.time() < deadline and not (os.path.exists(target) and os.path.getmtime(target) >= started):
            time.sleep(2)
    wait_idle(args.cap, "menu", through_play=True)
    entries = console_since(cursor)
    if args.expect_log and not any(args.expect_log in (e.get("message") or "") for e in entries):
        # The line may be logged a moment after the Editor reports idle.
        time.sleep(5)
        entries = console_since(cursor)
    errors = [e for e in entries if e.get("level") in ("error", "exception", "assert")]
    problems = []
    if not ok:
        problems.append("the call reported: " + error_text(data, raw))
    if args.expect_log and not any(args.expect_log in (e.get("message") or "") for e in entries):
        problems.append('no console line contains "%s"' % args.expect_log)
    if target:
        if not os.path.exists(target):
            problems.append("%s does not exist" % args.expect_file)
        elif os.path.getmtime(target) < started:
            problems.append("%s was not written by this run" % args.expect_file)
    print("menu: %s, %d console errors, %.0f s" % ("FAILED" if problems or errors else "ok", len(errors), time.time() - started))
    for p in problems:
        print("  " + p)
    for e in errors[:6]:
        print("  error: " + short(e.get("message") or "", 260))
    if not args.expect_log and not args.expect_file and not problems and not errors:
        print("  nothing was checked beyond the console; verify the artefact the item writes")
    return FAILED if problems or errors else OK


def do_eval(args):
    path = os.path.abspath(args.file)
    if not os.path.exists(path):
        print("eval: %s does not exist" % args.file)
        return USAGE
    preflight("eval")
    ok, data, raw = cmd("script eval", ["--file", path, "--timeout", str(args.timeout)], args.timeout + 20)
    if not ok and re.search(r"5000\s*ms|main.thread|timed? ?out", raw, re.I):
        # The Editor gives an eval about five seconds on its main thread. Work that imports or
        # deletes assets overruns that and is reported as a timeout while it carries on.
        wait_idle(180, "eval")
        print("eval: reported a timeout, and the Editor is idle again. The code usually still ran:")
        print("  check what it writes before running it again, or the change lands twice.")
        return FAILED
    wait_idle(120, "eval")
    if not ok:
        print("eval: FAILED: " + error_text(data, raw).replace("Failed to execute command 'script': Command execution failed: ", ""))
        return FAILED
    print("eval: " + short(data if isinstance(data, str) else json.dumps(data), 3000))
    return OK


def do_delete(args):
    preflight("delete")
    failed = False
    for asset in args.assets:
        asset = asset.replace("\\", "/")
        on_disk = os.path.join(ROOT, asset)
        if not os.path.exists(on_disk):
            print("%s: not on disk, nothing to delete" % asset)
            continue
        ok, data, raw = cmd("asset delete", ["--asset", asset, "--confirm", "true"], 120)
        wait_idle(180, "delete")
        left = [p for p in (on_disk, on_disk + ".meta") if os.path.exists(p)]
        if left:
            failed = True
            print("%s: STILL PRESENT (%s)" % (asset, error_text(data, raw) if not ok else "the file or its .meta remains"))
        else:
            print("%s: deleted with its .meta" % asset)
    return FAILED if failed else OK


def do_set(args):
    preflight("set")
    params = ["--target", args.target, "--field", args.field, "--value", args.value]
    if args.component:
        params += ["--component", args.component]
    ok, data, raw = cmd("component set_field", params, 60)
    if not ok:
        print("set: FAILED: " + error_text(data, raw))
        return FAILED
    saved, _, sdata, sraw = eval_source(SAVE_CS)
    if not saved:
        print("set: the field was set in memory but the save failed: " + error_text(sdata, sraw))
        return FAILED
    where = data.get("assetPath") or data.get("hierarchyPath") or args.target
    print("set: %s.%s = %s on %s (%s), saved" % (data.get("type"), args.field, args.value, where, "asset" if data.get("assetPath") else "scene object"))
    asset = data.get("assetPath")
    key = re.split(r"[.\[]", args.field)[-1] if not args.field.endswith("]") else None
    if asset and key and os.path.exists(os.path.join(ROOT, asset)):
        try:
            with open(os.path.join(ROOT, asset), encoding="utf-8") as f:
                hits = [line.strip() for line in f if re.match(r"\s*-?\s*%s:" % re.escape(key), line)]
            for line in hits[:3]:
                print("  on disk: " + short(line, 160))
        except (OSError, UnicodeDecodeError):
            pass
    return OK


def main():
    parser = argparse.ArgumentParser(description="One call per Unity Editor action.")
    sub = parser.add_subparsers(dest="action", required=True)

    sub.add_parser("status", help="idle or not, Edit or Play mode, unsaved scenes, prefab stage").set_defaults(run=do_status)
    sub.add_parser("refresh", help="import changed assets, recompile, wait, report compile errors").set_defaults(run=do_refresh)

    p = sub.add_parser("test", help="run named fixtures, or a whole mode with --all")
    p.add_argument("fixtures", nargs="*", help="fixture class names, e.g. WallLayoutTests")
    p.add_argument("--all", choices=["editmode", "playmode"])
    p.add_argument("--playmode", action="store_true", help="the named fixtures are PlayMode fixtures")
    p.add_argument("--no-refresh", action="store_true", help="skip the refresh and compile before the run")
    p.add_argument("--cap", type=int, help="seconds to wait for a result")
    p.set_defaults(run=do_test)

    p = sub.add_parser("menu", help="invoke a menu item, wait for idle, report console errors")
    p.add_argument("path")
    p.add_argument("--expect-log", help="text a console line written by the item must contain")
    p.add_argument("--expect-file", help="file the item must have written")
    p.add_argument("--cap", type=int, default=120, help="seconds to wait for the Editor to go idle")
    p.set_defaults(run=do_menu)

    p = sub.add_parser("eval", help="run a C# file in the Editor")
    p.add_argument("file")
    p.add_argument("--timeout", type=int, default=180)
    p.set_defaults(run=do_eval)

    p = sub.add_parser("delete", help="delete assets and their .meta files through the Editor")
    p.add_argument("assets", nargs="+")
    p.set_defaults(run=do_delete)

    p = sub.add_parser("set", help="set a serialized field on an asset or scene object, then save")
    p.add_argument("target", help="asset path, or a scene object's hierarchy path")
    p.add_argument("field")
    p.add_argument("value")
    p.add_argument("--component")
    p.set_defaults(run=do_set)

    args = parser.parse_args()
    sys.exit(args.run(args))


if __name__ == "__main__":
    main()
