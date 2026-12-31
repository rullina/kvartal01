"""Run a batch or feed an idle, isolated local replay. Python 3.10+, Windows."""
import argparse, os, subprocess, sys, time, uuid, json, re, hashlib
from pathlib import Path
def audit(data,rows):
 sections=data.split("KV-SUITE START ")[1:]
 for row,section in zip(rows,sections):
  case=row["name"]
  if "-" not in case:continue
  engine,weapon,target,*duration=case.split("-")
  positive=target not in ("far","side")
  if engine not in ("arsa","open"):raise ValueError("Unknown actor")
  checks={"lane":f"KV-LANE selected={engine} " in section,
          "hit":bool(re.search(r"KV-FIRST .*hits=1 contacts=1 pin="+str(positive),section))}
  checks["probe"]=f"KV-SHOT engine={engine} source={weapon} " in section and "correct=True" in section
  if positive:
   checks["held"]=bool(re.search(r"KV-LIVE .*alive=True pin=True samples="+("900" if duration else "172"),section))
   checks["held"]&="held=True" in section
   metrics=re.search(r"drift=([0-9.,]+) wall=([0-9.,]+) free=([0-9.,]+)",section)
   if metrics:
    d,w,f=(float(m.replace(",",".")) for m in metrics.groups())
    row.update(drift=d,wall=w,free=f,stable="stable=True" in section)
   else:checks["metrics"]=False
  else:
   checks["rejected"]=("KV-CONTROL rejected=True") in section
  if target=="release": checks["release"]=("KV-RELEASE before=True released=True") in section
  if target=="reset": checks["reset"]=("KV-RESET before=True removed=True noRefund=True") in section
  else:checks["pickup"]="KV-PICKUP recovered=True" in section
  row["checks"]=checks
  if not all(checks.values()):row["status"]="FAIL"
 return [r["name"] for r in rows if r.get("stable")==False]
def main():
 p=argparse.ArgumentParser()
 p.add_argument("cases",nargs="+")
 p.add_argument("--player",type=Path,default=Path(__file__).resolve().parent/"Win64")
 p.add_argument("--runs",type=Path,default=Path.cwd()/"runs")
 p.add_argument("--pictures",action="store_true")
 p.add_argument("--watch",action="store_true")
 p.add_argument("--send",type=Path)
 p.add_argument("--size",default="960x540")
 a=p.parse_args()
 if not all(re.fullmatch("[a-z0-9-]{1,36}",s) for s in a.cases) or len(a.cases)>96: p.error("Invalid cases")
 for case in a.cases:
  if "-" in case and not re.fullmatch(r"(arsa|open)-(arrow|bolt)-(torso|limb|release|reset|side|far)(-long)?",case):
   p.error("Unsupported test case")
 if a.send:
  folder=a.send.resolve()
  if not re.fullmatch("[0-9a-f]{32}",folder.name) or not (folder/"ready.txt").is_file():p.error("Session not ready")
  new=folder/(uuid.uuid4().hex+".tmp")
  new.write_text(",".join(a.cases))
  new.rename(folder/"next.txt")
  return 0
 folder=a.runs.resolve()/uuid.uuid4().hex
 folder.mkdir(parents=True)
 log=folder/"suite.log"
 player=a.player.resolve()
 exe=player/"Kvartal01.exe"
 width,height=a.size.split('x')
 args=[str(exe),*(['-kvPictures'] if a.pictures else ['-batchmode']),'-kvGameReplay','play','-kvSuite',','.join(a.cases),*(['-kvWatch'] if a.watch else []),'-screen-fullscreen','0','-screen-width',width,'-screen-height',height,'-job-worker-count','2','-logFile',str(log)]
 env=dict(os.environ,KVARTAL_SETTINGS_DIR=str(folder))
 env.pop('KVARTAL_ROUTE_TRACE',None)
 si=subprocess.STARTUPINFO();si.dwFlags|=subprocess.STARTF_USESHOWWINDOW;si.wShowWindow=4 if a.pictures else 0
 start=time.monotonic()
 with subprocess.Popen(args,cwd=player,startupinfo=si,env=env) as proc:
  print('PROFILE',folder,'PID',proc.pid,flush=True)
  deadline=time.monotonic()+100
  last=None
  while proc.poll() is None:
   marker=folder/'ready.txt'
   if log.exists():
    state=(log.stat().st_size,marker.exists())
    if last!=state:
     deadline=time.monotonic()+(145 if state[1] else 240)
     if state[1] and not (last and last[1]):print('READY',flush=True)
     last=state
   if time.monotonic()>deadline:
    proc.kill()
    proc.wait()
    break
   time.sleep(.2)
 elapsed=time.monotonic()-start
 data=log.read_text("utf-8-sig",errors="replace") if log.exists() else ""
 rows=[]
 for line in data.splitlines():
  if line.startswith('KV-SUITE END '):
   rows.append(dict(re.findall(r'(\w+)=([^ ]+)',line)))
  elif re.search(r'KV-REPLAY FAIL|Exception:|Crash!!!|Assertion failed|KV-SCHOOL fixture |KV-ONE RECOVER |Shader error|missing script|not supported on this GPU',line,re.I):print(line[:185])
 warnings=audit(data,rows)
 if warnings:print("Motion outside tolerance:",", ".join(warnings))
 issues=[r["name"] for r in rows if r["status"]!="OK"]
 ok=proc.returncode==0 and [r["name"] for r in rows[:len(a.cases)]]==a.cases and len(rows)==data.count("KV-SUITE START ") and not issues and ('KV-SUITE DONE total='+str(len(rows))+' failed=0') in data and not re.search(r'KV-REPLAY FAIL|Exception:|Crash!!!|Assertion failed|KV-SCHOOL fixture |KV-ONE RECOVER |Shader error|missing script|not supported on this GPU',data,re.I)
 print("OK" if ok else "FAIL",len(rows),"cases",round(elapsed,2),"s",issues,flush=True)
 (folder/"suite.json").write_text(json.dumps(dict(player=str(player),elapsed=elapsed,pid=proc.pid,exit=proc.returncode,success=ok,motionWarnings=warnings,rows=rows,sha256=hashlib.sha256(log.read_bytes() if log.exists() else b"").hexdigest()),indent=1))
 return 0 if ok else 1
if __name__=="__main__":sys.exit(main())
