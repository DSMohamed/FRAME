"""Run on an isolated test copy of FRAME under work/. Uses only the Python standard library."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid, math
from array import array
ROOT = pathlib.Path(__file__).resolve().parents[1]
APP = (ROOT / "work" / (sys.argv[1] if len(sys.argv)>1 else "debug02")).resolve()
assert APP.parent == ROOT / "work"
ff = APP / "MediaTools" / "ffmpeg.exe"
probe = APP / "MediaTools" / "ffprobe.exe"
testname = "Test-" + uuid.uuid4().hex[:7]
out = ROOT / "work" / testname
out.mkdir()
print("Test path",out,flush=True)
flags = sp.CREATE_NO_WINDOW
def run(*args):
    return sp.check_output(list(map(str,args)),creationflags=flags)
def ffmpeg(*args):
    return run(ff,"-v","error","-nostdin",*args)
os.environ["DOTNET_ROOT"]=str(ROOT / "tools" / "dotnet")
p = sp.Popen([APP/"FRAME.exe","--mcp"],stdin=sp.PIPE,stdout=sp.PIPE,text=True,encoding="utf-8",creationflags=flags)
seq = 0
def rpc(method,params):
    global seq
    seq += 1
    p.stdin.write(json.dumps(dict(id=seq,jsonrpc="2.0",method=method,params=params))+"\n")
    p.stdin.flush()
    res=json.loads(p.stdout.readline())
    assert res["id"]==seq and "result" in res, res
    return res["result"]
def call(tool, fail=False, **kw):
    r=rpc("tools/call",dict(name="frame_"+tool,arguments=kw))
    if fail:
        assert r.get("isError"),r
        print("Expected rejection:",r["content"][0]["text"],flush=True)
        return
    assert not r.get("isError"),r
    if tool=="preview":return r["content"]
    return json.loads(r["content"][0]["text"])
def state():
    return call("status")
def render(name,encoder="cpu",height=720):
    started=time.monotonic()
    job=call("export",name=name,height=height,encoder=encoder)
    while job["state"]=="rendering":
        assert time.monotonic()-started<120,job
        time.sleep(.25)
        job=state()["export"]
    assert job["state"]=="complete",job
    print("Export",name,round(time.monotonic()-started,2),"seconds",flush=True)
    return pathlib.Path(job["path"])
def info(path):
    return json.loads(run(probe,"-v","error","-show_entries","stream=codec_name,width,height,nb_frames,duration,sample_rate","-of","json",path))["streams"]
def snaps(numbers,prefix="frame",**kw):
    for i in range(0,len(numbers),6):
        frames=numbers[i:i+6]
        content=call("preview",frames=frames,**kw)
        for n,r in zip(frames,content[1::2],strict=True):
            b=base64.b64decode(r["data"])
            assert b.startswith(b"\x89PNG")
            (out/f"{prefix}{n}.png").write_bytes(b)
def pixels(path,n=0):
    return ffmpeg("-ss",str(n/30),"-i",path,"-vf","scale=80:46","-frames:v","1","-pix_fmt","rgb24","-f","rawvideo","pipe:1")
def check_preview(file,numbers,prefix="frame",limit=8):
    errors={}
    for n in numbers:
        a=pixels(file,n)
        b=pixels(out/f"{prefix}{n}.png")
        assert a and len(a)==len(b)
        errors[n]=round(sum(abs(i-j) for i,j in zip(a,b))/len(a),2)
    print("8-bit mean absolute difference by frame",errors,flush=True)
    assert max(errors.values())<limit, errors
def audio_rms(file):
    raw=ffmpeg("-i",file,"-vn","-ac","1","-ar","8000","-f","s16le","pipe:1")
    ss=array("h",raw)
    return [round(math.sqrt(sum(x*x for x in ss[t:t+2000])/2000)) for t in range(0,len(ss)-1999,2000)]
try:
    init=rpc("initialize",dict(protocolVersion="2025-11-25",capabilities={},clientInfo=dict(name="FRAME test",version="1")))
    p.stdin.write('{"jsonrpc":"2.0","method":"notifications/initialized"}\n')
    tools=rpc("tools/list",{})["tools"]
    assert len(tools)>=10
    print("Connected",init["serverInfo"],len(tools),"tools",flush=True)
    print(call("launch"),flush=True)
    if state()["dirty"]:call("project",action="save",name=testname+"-recovered")
    call("project",action="example")
    project=state()["project"]
    clips=project["clips"]
    c1,c2,c3=[c["id"] for c in clips if c["track"]=="V1"]
    title,end=[c["id"] for c in clips if c["track"]=="T"]
    media=call("import",paths=[str(ROOT/"showcase"/"Aerostat.mp4")])["assets"][0]
    call("edit",operations=[dict(op="delete",clipId=c2),dict(op="remove_asset",assetId=project["assets"][1]["id"]),dict(op="update",clipId=title,text="Adrift")])
    c2=call("edit",operations=[dict(op="add",assetId=media["id"],track="V1",startFrame=120)])["clipIds"][0]
    job=call("track",action="start",clipId=c2,mode="analyze",box=dict(left=338/640,top=77/360,width=62/640,height=78/360))
    while job["state"]=="running":
        time.sleep(.35);job=call("track",action="status",includePoints=True)
    print("Tracking",job["state"],job["message"],flush=True)
    assert job["state"]=="complete",job["message"]
    errs=[math.hypot(pt["x"]*640-(369+1.2*i),pt["y"]*360-(116-.475*i+4.5*math.sin((i+1)*.07))) for i,pt in enumerate(job["points"])]
    print("Maximum and mean position errors (px at 640x360)",max(errs),sum(errs)/len(errs),flush=True)
    assert max(errs)<6
    label=call("track",action="apply",mode="label",text="Aurora",dy=.31)["appliedClipId"]
    call("edit",operations=[dict(op="update",clipId=label,size=40,fadeIn=23,fadeOut=14,color="#FFEDCF")])
    def key(cid,prop,f,v,ease="smooth",**kw):
        return dict(op="key",clipId=cid,property=prop,frame=f,value=v,ease=ease,**kw)
    call("motion",operations=[
        key(c1,"zoom",0,1,"bezier",x1=.23,y1=.05,x2=.56,y2=.98),key(c1,"zoom",119,1.21),
        key(c1,"x",0,0),key(c1,"x",119,-.053),
        dict(op="preset",clipId=c1,preset="sunset"),
        key(title,"zoom",0,.86,"easeOut"),key(title,"zoom",54,1.02),key(title,"zoom",105,1.06),
        key(title,"y",0,.09,"easeOut"),key(title,"y",56,.01),
        dict(op="transition",clipId=c2,style="dissolve",lengthFrames=21),
        dict(op="transition",clipId=c3,style="iris",lengthFrames=27),
        key(c3,"zoom",0,1.21),key(c3,"zoom",119,1),
        dict(op="effect",clipId=c3,property="vignette",value=.32),
        key(end,"opacity",0,.05),key(end,"opacity",18,1),
        key(end,"zoom",0,.9),key(end,"zoom",92,1.13)
    ])
    snaps([0,90,130,170,217,252,307],"show")
    saved=call("project",action="save",name=testname+"-Adrift")["fileName"]
    demo=json.loads(pathlib.Path(saved).read_text(encoding="utf-8"))
    demo["name"]="Adrift"
    for a in demo["assets"]:a["path"]=pathlib.Path(a["path"]).name
    (ROOT/"showcase"/"Adrift.frame").write_text(json.dumps(demo,ensure_ascii=False,indent=2),encoding="utf-8")
    print("SHOWCASE READY",flush=True)
finally:
    try:
        if state()["dirty"]:call("project",action="save",name=testname+"-diagnostic")
    finally:
        p.stdin.close()
        p.wait(timeout=10)
