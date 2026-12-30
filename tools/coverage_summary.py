#!/usr/bin/env python3
"""Union Coverlet JSON hit points from one solution coverage run (Python 3)."""

import argparse
import json
from pathlib import Path


def summarize(directory):
    projects = {"Booking." + name: ({}, {}) for name in (
        "Domain", "Application", "Infrastructure", "Api")}
    reports = sorted(Path(directory).rglob("coverage.json"))
    if not reports:
        raise ValueError("No coverage.json files found; collect JSON coverage first.")
    seen = set()
    for report in reports:
        for module, documents in json.loads(report.read_text()).items():
            project = Path(module).stem
            if project not in projects:
                continue
            seen.add(project)
            lines, branches = projects[project]
            for document, classes in documents.items():
                # Stable source-relative identity also permits equivalent checkout paths.
                source = document.replace("\\", "/").split("/src/", 1)[-1]
                for class_name, methods in classes.items():
                    for method, points in methods.items():
                        for line, hits in points["Lines"].items():
                            key = (source, line)
                            lines[key] = lines.get(key, False) or hits > 0
                        for branch in points["Branches"]:
                            key = (source, class_name, method, *(branch[field] for field in (
                                "Line", "Offset", "EndOffset", "Path", "Ordinal")))
                            branches[key] = branches.get(key, False) or branch["Hits"] > 0
    if seen != set(projects):
        raise ValueError("Missing production modules: " + ", ".join(sorted(set(projects) - seen)))
    print("| Project | Lines covered / total | Line % | Branches covered / total | Branch % |")
    print("| --- | ---: | ---: | ---: | ---: |")
    for project, (lines, branches) in projects.items():
        counts = [(sum(points.values()), len(points)) for points in (lines, branches)]
        cells = [f"{hit} / {total} | {100 * hit / total:.2f}" if total else "0 / 0 | n/a"
                 for hit, total in counts]
        print(f"| {project} | " + " | ".join(cells) + " |")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("directory", help="Results directory for a single solution coverage run")
    args = parser.parse_args()
    try:
        summarize(args.directory)
    except (ValueError, KeyError, OSError) as error:
        parser.exit(1, f"Coverage summary failed: {error}\n")
