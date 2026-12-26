"""Run on an isolated test copy of FRAME under work/. Uses only the Python standard library."""
import base64, json, os, pathlib, subprocess as sp, sys, time, uuid, math
from array import array
ROOT = pathlib.Path(__file__).resolve().parents[1]
APP = (ROOT / "work" / (sys.argv[1] if len(sys.argv)>1 else "precisionQA")).resolve()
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
    assert init['serverInfo']['version']=='0.3.0'
    call('project',action='new')
    a=call('import',paths=[str(next((APP/'Example').glob('01*.mp4')))])['assets'][0]['id']
    ids=call('edit',operations=[dict(op='add',assetId=a,sourceSeconds=.5,lengthFrames=30) for _ in range(3)])['clipIds']
    def row():
        return sorted([(c['start'],c['length'],round(c['in'],3)) for c in state()['project']['clips']])
    for action in ['roll','slide','slip','ripple','stretch','insert','overwrite','lift','extract']:
        call('precision',action=action,clipId=ids[1],track='V1',assetId=a,frames=20 if action=='stretch' else 6,startFrame=42)
        print(action,row())
        assert state()['durationFrames']=={'insert':96,'extract':84,'ripple':96}.get(action,90)
        call('history',action='undo')
        assert row()==[(0,30,.5),(30,30,.5),(60,30,.5)]
    call('precision',action='marker',label='beat',startFrame=22)
    file=call('project',action='save',name=testname)['fileName']
    call('project',action='open',path=file)
    assert state()['project']['markers'][0]['label']=='beat'
    call('precision',action='unmark',startFrame=22)
    assert not state()['project']['markers']
    call('project',action='save',name=testname+'-end')
    call('project',action='showcase')
    snaps([0,180])
    print('PRECISION PASS')
finally:
    p.stdin.close()
    p.wait(timeout=10)
