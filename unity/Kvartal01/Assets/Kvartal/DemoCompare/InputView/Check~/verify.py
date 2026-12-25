"""Run the C1 checks without adding a Unity-generated project or build products to Assets."""
import argparse
from pathlib import Path
import subprocess
import tempfile
import xml.etree.ElementTree as ET

here = Path(__file__).resolve().parent
parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument("--contracts", type=Path, help="B1 Contracts source directory (optional)")
args = parser.parse_args()
sources = [here.parent / "InputViewMode.cs", here.parent / "Tests/Editor/InputViewModeTests.cs"]
contracts = (args.contracts or here.parent.parent / "Contracts").resolve()
b1 = [contracts / "IDemoBackend.cs", contracts / "DemoSession.cs"]
if all(p.is_file() for p in b1):
    sources.extend([here / "CandidateHandshakeTests.cs", *b1])
    print("B1 found. Running the standalone C1 tests and the candidate handshake.", flush=True)
elif args.contracts:
    parser.error("The specified Contracts directory is missing IDemoBackend.cs or DemoSession.cs")
else:
    print("No B1 checkout. Running only the standalone C1 tests.", flush=True)

with tempfile.TemporaryDirectory(prefix="kvartal-c1-") as temp:
    project = Path(temp) / "C1.Check.csproj"
    root = ET.Element("Project", Sdk="Microsoft.NET.Sdk")
    props = ET.SubElement(root, "PropertyGroup")
    for key, val in {"TargetFramework": "net8.0", "IsTestProject": "true",
                     "EnableDefaultCompileItems": "false"}.items():
        ET.SubElement(props, key).text = val
    items = ET.SubElement(root, "ItemGroup")
    for path in sources:
        ET.SubElement(items, "Compile", Include=str(path))
    for name, version in {"Microsoft.NET.Test.Sdk": "17.12.0", "NUnit": "3.14.0",
                          "NUnit3TestAdapter": "4.6.0"}.items():
        ET.SubElement(items, "PackageReference", Include=name, Version=version)
    ET.ElementTree(root).write(project, encoding="utf-8", xml_declaration=True)
    result = subprocess.run(["dotnet", "test", str(project), "--logger", "console;verbosity=normal"], cwd=temp)
    raise SystemExit(result.returncode)
