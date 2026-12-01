"""Where the Unity install this project uses keeps its compiler and runtimes.

Shared by the tools that compile or run C# without the Editor. The version comes from
ProjectSettings/ProjectVersion.txt, so an Editor upgrade needs no change here.
"""

import os
import re

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))


def unity_data_dir():
    """The install's Editor/Data directory. $UNITY_PATH (the path to Unity.exe, the variable
    the PowerShell helpers read) wins over the default Hub location."""
    exe = os.environ.get("UNITY_PATH")
    if exe:
        return os.path.join(os.path.dirname(exe), "Data").replace(chr(92), "/")
    with open(os.path.join(ROOT, "ProjectSettings", "ProjectVersion.txt"), encoding="utf-8") as f:
        found = re.search(r"^m_EditorVersion:\s*(\S+)", f.read(), re.M)
    if not found:
        raise SystemExit("could not read the Editor version from ProjectSettings/ProjectVersion.txt")
    return "C:/Program Files/Unity/Hub/Editor/%s/Editor/Data" % found.group(1)
