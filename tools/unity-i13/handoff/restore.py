"""Adapted from the Boss I-13 handoff. Run from a fresh directory with Python 3.10+, Git and curl. No game or CI launches."""
from hashlib import sha256
from pathlib import Path
from zipfile import ZipFile
import shutil, subprocess, sys
rev='3a8bb8e9dce68eeb359bff014d2db4951c333571'
def digest(p):
 h=sha256()
 with p.open('rb') as f:
  for block in iter(lambda:f.read(1048576),b''):h.update(block)
 return h.hexdigest()
def fetch(repo,asset,out,expected):
 p=Path(out)
 if not p.exists():
  tmp=p.with_suffix('.partial')
  subprocess.run(['curl','-fsSL','--retry','2','-H','Accept: application/octet-stream',f'https://api.github.com/repos/rullina/{repo}/releases/assets/{asset}','-o',str(tmp)],check=True)
  if digest(tmp)!=expected:raise ValueError(out+' checksum')
  tmp.rename(p)
 if digest(p)!=expected:raise ValueError(out+' checksum')
 return p
def extract(z,dest):
 for i in z.infolist():
  if ':' in i.filename or i.filename.startswith('/') or '..' in Path(i.filename).parts or '\\' in i.filename:raise ValueError(i.filename)
 z.extractall(dest)
if any(p.name not in {'Win64.zip','Tony.zip'} for p in Path.cwd().iterdir()):
 sys.exit('Use a new empty directory. Only pre-downloaded Win64.zip and Tony.zip are allowed.')
win=fetch('kvartal01',915758340,'Win64.zip','e33bba26e22ae6fe078894c1b1fee1e331a683a9691fc79bd57ab3bef2327307')
tony=fetch('assets',915565708,'Tony.zip','1f8feee6185ef9bf16f46b51cb80c5e1d1d0e13d22557ab2fd89a43cc1ce110e')
subprocess.run(['git','init','-q','i13'],check=True)
def git(*args):return subprocess.check_output(['git','-C','i13',*args],text=True).strip()
git('remote','add','origin','https://github.com/rullina/kvartal01.git')
git('fetch','-q','--depth=1','origin',rev)
git('checkout','-q','--detach',rev)
if git('rev-parse','HEAD^{tree}')!='087198e60bf529d728af55b14246b04072d84267':raise ValueError('unexpected tree')
with ZipFile(tony) as z: extract(z,'.')
tate=Path('Tony/I13-Tate-Handoff-4b5e560.zip')
if digest(tate)!='811bda5fe638105866aff80de59316d6d3b8c746d5e6a86249a206ab439d914c':raise ValueError('Tate')
with ZipFile(tate) as z:extract(z,'.')
p=Path('integrated')
with ZipFile(win) as z:
 text=z.read('build.txt').decode('utf-8-sig')
 if rev not in text or 'CourtyardNiva' not in text:raise ValueError(text)
 extract(z,p)
for name in ['arsa_c_abi.dll','delirium_physics.dll','ARSA-LICENSE.txt','ARSA-NOTICE.txt','Open-CREDITS.md.txt','Open-LICENSE.txt']:
 shutil.copy2(Path('I13-Tate/Win64')/name,p/name)
for file,h in [('arsa_c_abi.dll','cd7f754b50cb5f93bba354c434b0ee0ba4917698c0d5b0ac6721f19f7cbf6902'),('delirium_physics.dll','3e17d200afa3a0ea03639ec098af95b1a139d6de2e20cd2567ee06382498ee15')]:
 if digest(p/file)!=h:raise ValueError(file)
shutil.copy2('i13/credits/i13-zvezda.md',p/'I13-CREDITS.md')
print(text,'Ready. No game process was started.')
