"""Build the isolated Win64 Mono bench in a local copy of the 6000.3.30f1 Courtyard player."""
import json, os, sys, subprocess, shutil
from pathlib import Path
here=Path(__file__).resolve().parent
repo=here.parents[1]
k=repo/'unity/Kvartal01/Assets/Kvartal'
out,arsa,od=map(lambda p:Path(p).resolve(),sys.argv[1:4])
data=out/'Courtyard_Data'
managed=data/'Managed'
(out/"I13").mkdir(exist_ok=True)
shutil.copy(k/"Zvezda/Resources/ZvezdaHUD.bytes",out/"I13")
assert (out/'Courtyard.exe').is_file() and (out/'COURTYARD-SOURCE.txt').read_text().strip()=='76927f311ebdf0037d49c7d0930eec9832262df2'
for src in [arsa/'target/x86_64-pc-windows-gnu/release/arsa_c_abi.dll',od/'SDK/bin/windows/delirium_physics.dll']:
 shutil.copy(src,out)
for pkg,src in [('arsa',arsa),('open',od)]:
 for f in ['NOTICE','CREDITS.md','LICENSE']:
  if (src/f).exists():shutil.copy(src/f,out/(pkg+'-'+f+'.txt'))
def add(file,key,value):
 p=data/(file+'.json')
 d=json.loads(p.read_text())
 if value not in d[key]:
  d[key].append(value)
  if key=='names':d['types'].append(16)
  p.write_text(json.dumps(d))
add('ScriptingAssemblies','names','Kvartal.Zvezda.dll')
add('RuntimeInitializeOnLoads','root',dict(assemblyName='Kvartal.Zvezda',nameSpace='Kvartal.I13',className='Bench',methodName='Boot',loadTypes=0,isUnityClass=False))
csc=next((Path(os.environ['DOTNET_ROOT'])/'sdk').glob('8.*/Roslyn/bincore/csc.dll'))
sources=[*here.glob('*.cs'),*(k/'Zvezda').glob('*.cs'),arsa/'bindings/unity/Runtime/ArsaNative.cs']
for path in ['Contracts','Core/Ballistics','Weapons','Vehicles/Drive','Vehicles/Niva','Vehicles/NivaUnity']:
 sources.extend((k/path).glob('*.cs'))
for path in ['DemoPistol/D1'+x for x in ['Session','Loop','View','Impact','Target']]+['Vehicles/NivaPilot/NivaPilotCar','DemoAudio/DemoMix','DemoAudio/CombatMix','DemoAudio/CombatSignal']:
 sources.append(k/(path+'.cs'))
sources.extend(p for p in (k/'DemoAudio').glob('*.cs') if p not in sources)
refs=[f'-r:{p}' for p in managed.glob('*.dll') if not p.name.startswith('Kvartal.')]
subprocess.run(['dotnet',csc,'-nologo','-nostdlib','-optimize+','-target:library','-define:UNITY_5_3_OR_NEWER,UNITY_STANDALONE_WIN,ENABLE_INPUT_SYSTEM,ENABLE_LEGACY_INPUT_MANAGER,I13_PORTABLE','-out:'+str(managed/'Kvartal.Zvezda.dll'),*refs,*sources],check=True)
