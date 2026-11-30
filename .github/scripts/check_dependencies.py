#!/usr/bin/env python3
"""Opens one GitHub issue per dependency whose latest stable version has a newer major.minor than the minimum declared in package.json.

It only reports: it never edits package.json. The listing page shows the declared range, so the page changes only when a person raises
it and releases. One issue per dependency and major.minor (open or closed), so a patch release or a closed issue never reopens anything.

Usage: check_dependencies.py <package.json> [--dry-run]   (needs GH_TOKEN and the gh CLI unless --dry-run)
       check_dependencies.py --self-test
"""
import json
import os
import re
import subprocess
import sys
import urllib.request

# Public VPM listings searched for each dependency in package.json (the first that knows it wins).
LISTINGS = ["https://packages.vrchat.com/official?download", "https://vpm.nadena.dev/vpm.json"]
USER_AGENT = "vpm-dependency-check/1.0"


def parse(version):
    """(major, minor, patch) of a stable x.y.z version, else None (prereleases and odd tags are ignored)."""
    m = re.fullmatch(r"(\d+)\.(\d+)\.(\d+)", version)
    return tuple(int(g) for g in m.groups()) if m else None


def minimum_of(version_range):
    """The lowest version a range such as '>=1.15.0' or '^1.15.0' allows."""
    return parse(re.search(r"\d+\.\d+\.\d+", version_range).group())


def needs_issue(minimum, latest):
    """True when the latest version is a newer major.minor than the declared minimum (patches are noise)."""
    return latest[:2] > minimum[:2]


def fetch(url):
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=30) as response:  # follows redirects
        return json.load(response)


def latest_stable(name, listings):
    versions = [parse(v) for listing in listings for v in listing.get("packages", {}).get(name, {}).get("versions", {})]
    versions = [v for v in versions if v]
    return max(versions) if versions else None


def existing_titles():
    out = subprocess.run(["gh", "issue", "list", "--state", "all", "--limit", "500", "--json", "title"],
                         check=True, capture_output=True, text=True).stdout
    return {issue["title"] for issue in json.loads(out)}


def body(name, declared, latest):
    return (
        f"The latest stable `{name}` is **{'.'.join(map(str, latest))}**; Softform declares `{declared}` in "
        "`Packages/com.softform.core/package.json`.\n\n"
        "The listing page shows that declared range, so nothing changes until it is edited. To handle this:\n\n"
        "1. Test Softform against the new version (Unity Test Runner and an avatar build).\n"
        "2. If it works and needs nothing new, close this issue.\n"
        "3. If Softform needs the new version, raise the range in `package.json`, add a CHANGELOG line and release; "
        "the page then shows the new requirement.\n\n"
        "Opened by the Check Dependencies workflow. It opens one issue per dependency and major.minor."
    )


def self_test():
    assert parse("1.15.0") == (1, 15, 0) and parse("1.16.0-beta.1") is None and parse("latest") is None
    assert minimum_of(">=1.15.0") == (1, 15, 0) and minimum_of("^3.10.6") == (3, 10, 6)
    assert not needs_issue((1, 15, 0), (1, 15, 9))  # a patch is not reported
    assert needs_issue((1, 15, 0), (1, 16, 0)) and needs_issue((1, 15, 0), (2, 0, 0))
    assert not needs_issue((1, 15, 0), (1, 14, 7))  # an older latest (odd listing) is not reported
    lst = {"packages": {"a": {"versions": {"1.2.3": {}, "1.10.0": {}, "2.0.0-beta.1": {}}}}}
    assert latest_stable("a", [lst]) == (1, 10, 0) and latest_stable("b", [lst]) is None
    print("self-test ok")


def main(argv):
    if argv[0] == "--self-test":
        self_test()
        return 0
    dry_run = "--dry-run" in argv
    with open(argv[0], encoding="utf-8") as f:
        dependencies = json.load(f)["vpmDependencies"]
    listings = [fetch(url) for url in LISTINGS]  # a failure here fails the run, so it is noticed
    known = None if dry_run else existing_titles()
    for name, declared in dependencies.items():
        latest = latest_stable(name, listings)
        if latest is None:
            print(f"::warning::{name} is in no known listing; it was not checked")
            continue
        minimum = minimum_of(declared)
        version = ".".join(map(str, latest))
        if not needs_issue(minimum, latest):
            print(f"ok      {name} {declared} (latest {version})")
            continue
        title = f"Dependency update: {name} {latest[0]}.{latest[1]}"
        if dry_run:
            print(f"would open: {title}")
        elif title in known:
            print(f"known   {title}")
        else:
            subprocess.run(["gh", "issue", "create", "--title", title, "--body", body(name, declared, latest)], check=True)
            print(f"opened  {title}")
    return 0


if __name__ == "__main__":
    sys.exit(main(sys.argv[1:] or ["--self-test"]))
