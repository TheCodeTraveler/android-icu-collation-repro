"""Compares one host's observed C61-RESULT lines with its expected values and fails on any difference, so a run that never produced its results cannot pass."""
import argparse
import json
import os
import sys

LEGS = [
    ("Bug leg: .NET culture compare, sort, IndexOf and casing", ("compare.", "sort.", "indexof.", "casing.")),
    ("Mechanism leg: collation rule string shipped on the host (ICU4C, then ICU4J)", ("mechanism.", "icu4j.mechanism.")),
    ("Fix-approach leg: locale collator at secondary strength (ICU4C, then ICU4J)", ("fix.", "icu4j.fix.")),
    ("Workaround leg: .NET IgnoreCase | IgnoreKanaType | IgnoreWidth", ("workaround.",)),
]


def parse(path):
    observed, problems, done_count, duplicates = {}, [], None, []
    try:
        lines = open(path, encoding="utf-8", errors="replace").read().splitlines()
    except FileNotFoundError:
        return observed, [f"{path} does not exist: the app never ran"], None
    for line in lines:
        marker_at = line.find("C61-")
        if marker_at < 0:
            continue
        fields = line[marker_at:].split("\t")
        if fields[0] == "C61-RESULT" and len(fields) >= 3:
            if fields[1] in observed:
                duplicates.append(fields[1])
            observed[fields[1]] = "\t".join(fields[2:])
        elif fields[0] == "C61-DONE":
            done_count = int(fields[1].split("=")[1])
        elif fields[0] == "C61-ERROR":
            problems.append("app reported: " + " ".join(fields[1:])[:300])
    if done_count is None:
        problems.append("no C61-DONE marker: the app crashed or never finished")
    elif done_count != len(observed) + len(duplicates):
        problems.append(f"C61-DONE says {done_count} results but {len(observed) + len(duplicates)} were logged")
    problems += [f"duplicate result id {identifier}: the checks ran twice" for identifier in duplicates]
    return observed, problems, done_count


def main():
    arguments = argparse.ArgumentParser()
    arguments.add_argument("--host", required=True)
    arguments.add_argument("--expected", required=True)
    arguments.add_argument("--log", required=True)
    arguments.add_argument("--summary", required=True)
    arguments.add_argument("--results-json", required=True)
    arguments.add_argument("--versions")
    options = arguments.parse_args()

    expected = json.load(open(options.expected, encoding="utf-8"))
    observed, problems, _ = parse(options.log)
    asserted = {key: value for key, value in observed.items() if not key.startswith("info.")}

    all_prefixes = tuple(prefix for _, prefixes in LEGS for prefix in prefixes)
    uncovered = [key for key in expected if not key.startswith(all_prefixes)]
    problems += [f"expected key {key} is not covered by any leg, so it would never be checked" for key in uncovered]

    rows, mismatches = [], 0
    for title, prefixes in LEGS:
        rows.append(f"\n**{title}**\n\n| Check | Expected | Observed | Match |\n|---|---|---|---|")
        for key, expected_value in expected.items():
            if not key.startswith(prefixes):
                continue
            observed_value = asserted.get(key, "MISSING")
            match = observed_value == expected_value
            mismatches += 0 if match else 1
            rows.append(f"| `{key}` | `{expected_value}` | `{observed_value}` | {'yes' if match else '**NO**'} |")
    unexpected = sorted(set(asserted) - set(expected))
    problems += [f"result id {key} is not in the expected file" for key in unexpected]

    info_lines = [f"- `{key}` = `{value}`" for key, value in observed.items() if key.startswith("info.")]
    passed = mismatches == 0 and not problems and bool(asserted)
    text = [f"### {options.host}: {'PASS' if passed else 'FAIL'}", f"{mismatches} mismatching checks, {len(problems)} problems."]
    text += [f"- PROBLEM: {problem}" for problem in problems]
    text += rows
    if options.versions and os.path.exists(options.versions):
        text += ["\nVersions:", "```", open(options.versions, encoding="utf-8").read().strip(), "```"]
    if info_lines:
        text += ["\nInformational (not asserted):"] + info_lines
    open(options.summary, "w", encoding="utf-8").write("\n".join(text) + "\n")
    json.dump({"host": options.host, "passed": passed, "mismatches": mismatches, "problems": problems, "observed": observed},
              open(options.results_json, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
    print("\n".join(text))
    return 0 if passed else 1


sys.exit(main())
