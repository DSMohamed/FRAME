# SPDX-License-Identifier: MPL-2.0
"""Verify the source tree, local Windows package, installer and pre-launch MCP report."""
import hashlib
import json
import re
import os
from pathlib import Path
import shutil
import subprocess as sp
import sys
import tempfile
from media_tools import ff, probe

root = Path(__file__).resolve().parents[1]
app = (root / "work" / (sys.argv[1] if len(sys.argv)>1 else "qa081")).resolve()
assert app.parent == root / "work"
version = "0.8.1"
os.environ["DOTNET_ROOT"] = str(root / "tools" / "dotnet")

def digest(path):
    return hashlib.sha256(path.read_bytes().replace(b"\r\n", b"\n")).hexdigest()

for folder in (root, app):
    assert digest(folder / "LICENSE") == "fab3dd6bdab226f1c08630b1dd917e11fcb4ec5e1e020e2c16f83a0a13863e85"
    old = folder / "LICENSES" / "FRAME-through-v0.5.0-MIT.txt"
    assert digest(old) == "2900b9d2b43f7385391efdb17e6fd57284a34e5e71eb57231fca3acfdb719efa"
    assert f"/tree/v{version}" in (folder / "LICENSING.md").read_text(encoding="utf-8")
for folder in (root, root/"src", root/"tests", root/"native"):
    for path in folder.iterdir():
        if path.suffix in {".cs",".csproj",".xaml",".cpp",".hlsl",".cmd",".py",".ps1"}:
            assert b"SPDX-License-Identifier: MPL-2.0" in path.read_bytes().splitlines()[0],path

shell = shutil.which("pwsh") or "powershell.exe"
def run_ps(script,*args,expected=None):
    p = sp.run([shell,"-NoProfile","-NonInteractive","-File",str(script),*map(str,args)],
               stdout=sp.PIPE,stderr=sp.STDOUT,timeout=60)
    if expected is None:
        assert p.returncode == 0,p.stdout
    else:
        assert p.returncode != 0 and expected in p.stdout,p.stdout

verify = root / "Test-Distribution.ps1"
run_ps(verify,"-Path",app)
run_ps(app/"Install-FFmpeg.ps1","-VerifyOnly")
with tempfile.TemporaryDirectory(dir=root/"work") as tmp:
    scratch = Path(tmp)
    # Invalid input must fail even when a verified copy is already installed.
    bad = scratch/"invalid.zip"
    bad.write_bytes(b"invalid")
    run_ps(app/"Install-FFmpeg.ps1","-Archive",bad,expected=b"SHA-256 mismatch")
    # Simulate leftover tools in a mock package, never touch a working app.
    for f in app.rglob("*"):
        if f.is_file() and "Studio" not in f.relative_to(app).parts:
            dest=scratch/f.relative_to(app)
            dest.parent.mkdir(parents=True,exist_ok=True)
            dest.touch()
    run_ps(verify,"-Path",scratch)
    (scratch/"MediaTools"/"ffmpeg.exe").touch()
    run_ps(verify,"-Path",scratch,expected=b"External media binary")
for exe in (ff,probe):
    assert not exe.is_relative_to(app)
    info=sp.check_output([exe,"-version"])
    assert b"9.0.2" in info and b"--enable-gpl" in info and b"--enable-version3" in info
    notice=sp.check_output([exe,"-L"],stderr=sp.STDOUT)
    assert b"GNU General Public License" in notice and b"either version 3" in notice

def request(i,method,**params):
    return json.dumps(dict(jsonrpc="2.0",id=i,method=method,params=params))+"\n"
requests=(request(1,"initialize",protocolVersion="2025-11-25",capabilities={},clientInfo=dict(name="license-test",version="1"))
          + request(2,"tools/list")+request(3,"tools/call",name="frame_licenses",arguments={}))
response=sp.check_output([app/"FRAME.exe","--mcp"],input=requests.encode(),timeout=30)
init,listing,report=[json.loads(line)["result"] for line in response.splitlines()]
assert init["serverInfo"]["version"]==version
assert any(t["name"]=="frame_licenses" and t["annotations"]["readOnlyHint"] for t in listing["tools"])
# Keep the published tool inventory and JSON argument examples in sync.
guide=(root/"README.md").read_text(encoding="utf-8")
catalog={t["name"]:t["inputSchema"] for t in listing["tools"]}
for filename in ("ROADMAP.md","FEATURE_MATRIX.md","MCP_COVERAGE.md","PERFORMANCE.md"):
    assert digest(root/filename)==digest(app/filename),filename
coverage=(root/"MCP_COVERAGE.md").read_text(encoding="utf-8")
inventory=re.findall(r"^\| `(frame_\w+)` \| ([^|]+) \|",coverage,re.M)
assert sorted(tool for tool,_ in inventory)==sorted(catalog)
for tool,listed in inventory:
    props=catalog[tool]["properties"]
    actions=props.get("action",{}).get("enum",[])
    if "operations" in props:
        actions=props["operations"]["items"]["properties"]["op"]["enum"]
    assert (", ".join(actions) or "direct call")==listed,tool
table=guide.split("| Tool | Purpose |")[1].split("\n\n")[0]
assert sorted(re.findall(r"^\| (frame_\w+) \|",table,re.M))==sorted(catalog)
for tool,example in re.findall(r"^\| `?(frame_\w+)`? \| `(\{.*?\})` \|",guide,re.M):
    args=json.loads(example)
    schema=catalog[tool]
    assert set(schema["required"])<=set(args)<=set(schema["properties"]),tool
    for key,value in args.items():
        choices=schema["properties"][key].get("enum")
        assert choices is None or value in choices,(tool,key)
data=json.loads(report["content"][0]["text"])
assert data["version"]==version and data["license"]=="MPL-2.0"
assert data["source"]=="https://github.com/DSMohamed/FRAME/tree/v"+version
assert data["ffmpeg"]["installed"] and data["ffmpeg"]["distribution"]=="external"
assert Path(data["ffmpeg"]["licenseFile"])==ff.parent/"LICENSE"
print("LICENSING PASS", version, len(listing["tools"]), "MCP tools")
