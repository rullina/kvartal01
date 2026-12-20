#!/usr/bin/env python3
"""Stage two licensed packages in a disposable Unity checkout and add test probes."""
import argparse
import gzip
import re
import shutil
import tarfile
import tempfile
from pathlib import Path, PurePosixPath

PACKAGES = ("Final.IK.v2.5.unitypackage", "PuppetMaster.1.5.unitypackage")
PROBE = """using System;
using System.Linq;
using NUnit.Framework;
using UnityEngine;

namespace I13.RootMotion
{
    public sealed class InstalledPackages
    {
        [TestCase("RootMotion.Dynamics.PuppetMaster")]
        [TestCase("RootMotion.FinalIK.LimbIK")]
        public void UnityLoadsComponent(string name)
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType(name)).FirstOrDefault(candidate => candidate != null);
            Assert.That(type, Is.Not.Null, name);
            Assert.That(typeof(MonoBehaviour).IsAssignableFrom(type), Is.True, name);
        }

        [Test]
        public void GenericD2AcceptsThePairedBalanceInputs()
        {
            var type = AppDomain.CurrentDomain.GetAssemblies()
                .Select(assembly => assembly.GetType("I13.RootMotion.RootMotionD2Balance"))
                .FirstOrDefault(candidate => candidate != null);
            Assert.That(type, Is.Not.Null);
            var record = type.GetMethod("RecordBalance");
            Assert.That(record, Is.Not.Null);
            TestContext.WriteLine((string)record.Invoke(null, null));
        }
    }
}
"""


def read_package(archive, temporary):
    groups = {}
    with gzip.open(archive) as source, tarfile.open(fileobj=source, mode="r|") as files:
        for member in files:
            if not member.isfile() or "/" not in member.name:
                continue
            guid, kind = member.name.split("/", 1)
            if kind not in {"asset", "asset.meta", "pathname"}:
                continue
            if re.fullmatch(r"[a-f0-9]{32}", guid) is None:
                raise ValueError(f"{archive.name}: invalid asset GUID")
            entry = groups.setdefault(guid, {})
            content = files.extractfile(member)
            if kind == "pathname":
                path = PurePosixPath(content.read().decode("utf-8-sig").splitlines()[0].strip("\0"))
                if not path.parts or path.parts[0] != "Assets" or ".." in path.parts or chr(92) in str(path):
                    raise ValueError(f"{archive.name}: invalid asset path {path}")
                entry[kind] = path
            else:
                saved = temporary / (guid + "." + kind)
                with saved.open("wb") as target:
                    shutil.copyfileobj(content, target)
                entry[kind] = saved
    for guid, entry in groups.items():
        path = entry["pathname"]
        meta = entry["asset.meta"]
        if re.search(rb"^guid: " + guid.encode() + rb"\s*$", meta.read_bytes(), re.M) is None:
            raise ValueError(f"{archive.name}: wrong .meta for {path}")
        yield path, (guid, entry.get("asset"), meta)


def stage(bank, project):
    if not (project / "ProjectSettings/ProjectVersion.txt").is_file():
        raise ValueError(f"Open a Unity project under {project}")
    with tempfile.TemporaryDirectory(dir=project.parent) as temp:
        entries = {}
        for index, name in enumerate(PACKAGES):
            location = Path(temp) / str(index)
            location.mkdir()
            for path, data in read_package(bank / name, location):
                previous = entries.setdefault(path, data)
                if previous[0] != data[0] and (previous[1] or data[1]):
                    raise ValueError(f"Packages disagree on identity of {path}")

        for path, (_, asset, _) in entries.items():
            dest = project.joinpath(*path.parts)
            if asset is not None and (dest.exists() or dest.with_name(dest.name + ".meta").exists()):
                raise ValueError(f"Existing asset in test checkout: {path}")
        for path, (_, asset, meta) in sorted(entries.items()):
            dest = project.joinpath(*path.parts)
            dest.parent.mkdir(parents=True, exist_ok=True)
            if asset is None:
                dest.mkdir(exist_ok=True)
            else:
                shutil.copyfile(asset, dest)
            out = dest.with_name(dest.name + ".meta")
            if not out.exists():
                shutil.copyfile(meta, out)
        print(f"Staged {len(entries)} licensed asset paths outside Git.")


def add_probe(project):
    folder = project / "Assets/I13RootMotionImport"
    folder.mkdir()
    (folder / "I13.RootMotion.EditMode.asmdef").write_text(
        '{"name":"I13.RootMotion.EditMode","includePlatforms":["Editor"],'
        '"optionalUnityReferences":["TestAssemblies"]}\n', encoding="utf-8")
    (folder / "InstalledPackages.cs").write_text(PROBE, encoding="utf-8")
    runtime = project / "Assets/I13RootMotionRuntime"
    runtime.mkdir()
    shutil.copyfile(Path(__file__).with_name("i13-rootmotion") / "RootMotionD2Balance.cs",
                    runtime / "RootMotionD2Balance.cs")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("bank", type=Path)
    parser.add_argument("project", type=Path)
    args = parser.parse_args()
    stage(args.bank, args.project.resolve(strict=True))
    add_probe(args.project.resolve(strict=True))
