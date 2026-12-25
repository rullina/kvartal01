"""Build in a disposable checkout. Never edit the supplied ARSA source or the solver."""
import argparse
from pathlib import Path
import shutil
import subprocess
import tempfile

REV = 'f93b0d864304123d0ca2f792dc8d5a20e5de368a'
HERE = Path(__file__).resolve().parent
parser = argparse.ArgumentParser()
parser.add_argument('arsa', type=Path, help='local git checkout containing ' + REV)
parser.add_argument('out', type=Path, help='standalone staging directory outside Assets')
parser.add_argument('--win64', action='store_true')
args = parser.parse_args()
out = args.out.resolve()
out.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(dir=out) as work:
    src = Path(work) / 'ARSA'
    subprocess.run(['git', 'clone', '-q', '--no-checkout', str(args.arsa.resolve()), src], check=True)
    def run(*cmd):
        subprocess.run(cmd, cwd=src, check=True)
    run('git', 'checkout', '--detach', REV)
    with (src / 'bindings/c-abi/src/lib.rs').open('ab') as lib:
        for addition in (HERE.parent / 'impulse.rs', HERE / 'contact.rs'):
            lib.write(addition.read_bytes())
    cargo = ['-p', 'arsa-c-abi', '--release']
    target = 'x86_64-pc-windows-gnu'
    if args.win64:
        run('cargo', 'build', *cargo, '--target', target)
        binary = src / 'target' / target / 'release/arsa_c_abi.dll'
    else:
        run('cargo', 'test', *cargo, '--lib', '--', '--nocapture')
        run('cargo', 'build', *cargo)
        binary = src / 'target/release/libarsa_c_abi.so'
    shutil.copy2(binary, out)
    for name in ('LICENSE', 'NOTICE'):
        shutil.copy2(src / name, out / ('ARSA-' + name + '.txt'))
