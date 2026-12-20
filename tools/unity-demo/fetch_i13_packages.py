"""Fetch the two pinned release assets from ephemeral signed URLs."""
from pathlib import Path
import hashlib
import json
import sys
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler


EXPECTED = {
    "Final.IK.v2.5.unitypackage": (
        50176819, "d764ea0ff2a7c379731ef0ff8cde62f7aadabedd321e86f0b97eebd11fd8a8c0"),
    "PuppetMaster.1.5.unitypackage": (
        69202113, "03e126e93ba44be178dd102a7a318a0f8207350c9640068b903307d1c0afbed3"),
}


class DirectOnly(HTTPRedirectHandler):
    def redirect_request(self, *args, **kwargs):
        return None


def download(urls, output):
    if set(urls) != set(EXPECTED):
        raise ValueError("Unexpected release asset names")
    output.mkdir()
    client = build_opener(DirectOnly)
    for name, (size, digest) in EXPECTED.items():
        url = urls[name]
        parsed = urlsplit(url)
        if parsed.scheme != "https" or parsed.netloc != "release-assets.githubusercontent.com":
            raise ValueError("Unexpected release asset endpoint")
        temp = output / (name + ".partial")
        actual = hashlib.sha256()
        count = 0
        with client.open(url, timeout=30) as response, temp.open("xb") as target:
            for chunk in iter(lambda: response.read(1024 * 1024), b""):
                count += len(chunk)
                if count > size:
                    raise ValueError("Unexpected release asset size")
                actual.update(chunk)
                target.write(chunk)
        if count != size or actual.hexdigest() != digest:
            raise ValueError("Release asset integrity check failed")
        temp.rename(output / name)
        print(f"Verified {name} ({size} bytes)")


if __name__ == "__main__":
    try:
        download(json.load(sys.stdin), Path(sys.argv[1]))
    except Exception as error:
        # Some urllib exceptions contain the signed URL.
        print(f"Package input failed ({type(error).__name__}).", file=sys.stderr)
        sys.exit(1)
