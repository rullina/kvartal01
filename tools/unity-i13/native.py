"""Stage isolated x64 plugins next to the built game, never in Assets or a release."""
from pathlib import Path
import subprocess, sys, hashlib, shutil
here=Path(__file__).resolve().parent
out,work=map(lambda s:Path(s).resolve(),sys.argv[1:3])
out.mkdir(exist_ok=True,parents=True)
work.mkdir(exist_ok=True,parents=True)
def checkout(name,revision):
    src=work/name.split('/')[-1]
    if not src.exists():
        subprocess.run(['git','init','-q',src],check=True)
        subprocess.run(['git','fetch','-q','--depth=1','https://github.com/'+name+'.git',revision],cwd=src,check=True)
        subprocess.run(['git','checkout','--detach',revision],cwd=src,check=True)
    if subprocess.check_output(['git','rev-parse','HEAD'],cwd=src,text=True).strip()!=revision:
        raise RuntimeError('Unexpected revision '+str(src))
    return src
a=checkout('thecapibara/ARSA','f93b0d864304123d0ca2f792dc8d5a20e5de368a')
b=checkout('lucsss86/Open-Delirium-PlusPlus','2ff3653bf97b6edf44e1572fbdea45a8fd4b871c')
lib=a/'bindings/c-abi/src/lib.rs'
lib.write_bytes(subprocess.check_output(['git','show','HEAD:bindings/c-abi/src/lib.rs'],cwd=a)+(here/'impulse.rs').read_bytes()+(here/'duo-arsa/contact.rs').read_bytes())
target='x86_64-pc-windows-gnu'
subprocess.run(['cargo','build','-p','arsa-c-abi','--release','--target',target],cwd=a,check=True)
sdk=b/'SDK/bin/windows/delirium_physics.dll'
if hashlib.sha256(sdk.read_bytes()).hexdigest()!='3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15':
    raise ValueError('unexpected SDK binary')
for src in (sdk,a/'target'/target/'release/arsa_c_abi.dll'):
    shutil.copy2(src,out)
for prefix,root in [('ARSA',a),('Open',b)]:
    for name in ['LICENSE','NOTICE','CREDITS.md']:
        if (root/name).exists():shutil.copy2(root/name,out/(prefix+'-'+name+'.txt'))
