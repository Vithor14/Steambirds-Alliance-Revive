#!/usr/bin/env python3
"""Checks the translations of the launcher (Launcher/lang/*.json, against _template.json) and of Steambirds Video
Analyser (VideoAnalyser/lang/*.json, against the texts of ReleaseTools/lang/pt-BR.json that the analyser shows).

    python -I tools\\check_translations.py              every language
    python -I tools\\check_translations.py es fr        only these
    python -I tools\\check_translations.py --all        print every problem (default: the first 15 of each kind)

A release needs every language complete (docs\\releasing.md). Exit code 1 when a text is missing or broken.
Warnings (a file name, a code span) do not change the exit code: read them and decide.
"""

import glob
import json
import os
import re
import sys
from collections import Counter
from xml.etree import ElementTree

REPO = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LANG_DIR = os.path.join(REPO, "Launcher", "lang")
ANALYSER_DIR = os.path.join(REPO, "VideoAnalyser")
PLACEHOLDER = re.compile(r"\{\d+(?:,-?\d+)?(?::[^{}]*)?\}")
LINK = re.compile(r"\]\(([^)\s]+)\)")
CODE = re.compile(r"`([^`\n]+)`")
FILE_NAME = re.compile(r"[A-Za-z0-9_\-]+\.(?:json|exe|txt|png|gif|dll|ps1|md|zip|bytes|log)\b")


def line_mark(line):
    """The mark that starts a line of a help text (Launcher/UI/Help/HelpMarkup.cs), or "" for none."""
    if line.startswith("{figure:") or line.startswith("{shot:"):
        return line
    if line.startswith("## ") or line.startswith("=> "):
        return line[:3]
    if len(line) > 1 and line[1] == " " and line[0] in "%-+>@~":
        if line[0] == "%":
            # An icon item: "% Check words". "% of its health" is only a text that starts with a percent sign.
            icon = line[2:].split(" ", 1)[0]
            return line[:2] + icon + " " if icon[:1].isupper() else ""
        return line[:2]
    return ""


def problems(key, value):
    """The errors and the warnings of one translation, as (is_error, kind, detail)."""
    found = []
    if value == "":
        return [(True, "empty value", "")]

    wanted, got = sorted(PLACEHOLDER.findall(key)), sorted(PLACEHOLDER.findall(value))
    if wanted != got:
        found.append((True, "placeholders", "%s -> %s" % (wanted, got)))
    if key.count("{") != value.count("{") or key.count("}") != value.count("}"):
        found.append((True, "braces", "the number of { or } changed"))

    key_lines, value_lines = key.split("\n"), value.split("\n")
    if len(key_lines) != len(value_lines):
        found.append((True, "line breaks", "%d lines -> %d" % (len(key_lines), len(value_lines))))
    else:
        for one, two in zip(key_lines, value_lines):
            if line_mark(one) != line_mark(two):
                # A mark the English line has must stay. One that only the translation starts with matters in a help text alone.
                found.append((line_mark(one) != "", "help mark", "%r -> %r" % (line_mark(one), line_mark(two))))
                break

    if key.count("**") != value.count("**"):
        found.append((True, "bold marks", "%d -> %d" % (key.count("**"), value.count("**"))))
    if Counter(LINK.findall(key)) != Counter(LINK.findall(value)):
        found.append((True, "link targets", "%s -> %s" % (LINK.findall(key), LINK.findall(value))))
    if key.count("\\") != value.count("\\"):
        found.append((True, "backslashes", "%d -> %d" % (key.count("\\"), value.count("\\"))))
    if key.startswith(" ") != value.startswith(" ") or key.endswith(" ") != value.endswith(" "):
        found.append((True, "outer spaces", "a leading or trailing space changed"))

    spans, translated = Counter(CODE.findall(key)), Counter(CODE.findall(value))
    if sum(spans.values()) != sum(translated.values()):
        found.append((True, "code marks", "%d `spans` -> %d" % (sum(spans.values()), sum(translated.values()))))
    elif spans != translated:
        found.append((False, "code text changed", "%s -> %s" % (list((spans - translated).elements()), list((translated - spans).elements()))))
    lost = Counter(FILE_NAME.findall(key)) - Counter(FILE_NAME.findall(value))
    if lost:
        found.append((False, "file name not in the translation", ", ".join(lost.elements())))
    return found


def load(path):
    """The entries of a language file, in the order of the file, and the keys written more than once."""
    pairs = []

    def keep(items):
        pairs.extend(items)
        return dict(items)

    with open(path, encoding="utf-8-sig") as handle:
        data = json.load(handle, object_pairs_hook=keep)
    repeated = [key for key, count in Counter(key for key, _ in pairs).items() if count > 1]
    return data, repeated


def analyser_texts():
    """The texts Steambirds Video Analyser shows: the keys of the Release Tools' pt-BR.json that the files it is built
    from (VideoAnalyser.csproj) hold."""
    def expand(pattern):
        return glob.glob(os.path.normpath(os.path.join(ANALYSER_DIR, pattern.replace("\\", os.sep))), recursive=True)

    files = set(expand("*.cs"))
    for node in ElementTree.parse(os.path.join(ANALYSER_DIR, "VideoAnalyser.csproj")).iter():
        if node.tag in ("Compile", "Content") and node.get("Include"):
            excluded = {path for part in (node.get("Exclude") or "").split(";") if part for path in expand(part)}
            files.update(path for path in expand(node.get("Include"))
                         if path.endswith((".cs", ".js", ".html")) and path not in excluded)
    blob = []
    for path in sorted(files):
        with open(path, encoding="utf-8-sig") as handle:
            blob.append(handle.read())
    # A text written in two pieces ("a " + "b") is one text.
    blob = re.sub(r'"\s*\+\s*"', "", re.sub(r"'\s*\+\s*'", "", "\n".join(blob)))

    def shown(key):
        written = key.replace("\\", "\\\\").replace("\n", "\\n").replace("\t", "\\t")
        return ("'" + written.replace("'", "\\'") + "'" in blob or '"' + written.replace('"', '\\"') + '"' in blob
                or "`" + key + "`" in blob or (len(key) > 14 and key in blob))

    portuguese, _ = load(os.path.join(REPO, "ReleaseTools", "lang", "pt-BR.json"))
    return [key for key in portuguese if not key.startswith("_") and shown(key)]


def check(label, folder, code, texts, show_all):
    path = os.path.join(folder, code + ".json")
    try:
        data, repeated = load(path)
    except (OSError, ValueError) as error:
        print("%s: cannot be read: %s" % (label, error))
        return False

    wanted = set(texts)
    errors, warnings = {}, {}
    for key in repeated:
        errors.setdefault("key written twice", []).append((key, ""))
    if not data.get("_language"):
        errors.setdefault("no _language", []).append(("_language", ""))
    if data.get("_code") != code:
        errors.setdefault("_code differs from the file name", []).append(("_code", str(data.get("_code"))))
    for key in texts:
        if key not in data:
            errors.setdefault("missing", []).append((key, ""))
            continue
        for is_error, kind, detail in problems(key, data[key]):
            (errors if is_error else warnings).setdefault(kind, []).append((key, detail))
    for key in data:
        if not key.startswith("_") and key not in wanted:
            errors.setdefault("not in the template", []).append((key, ""))

    done = sum(1 for key in texts if data.get(key))
    print("%s: %d of %d texts, %d errors, %d warnings" % (
        label, done, len(texts), sum(map(len, errors.values())), sum(map(len, warnings.values()))))
    for title, group in (("error", errors), ("warning", warnings)):
        for kind, entries in sorted(group.items()):
            print("  %s, %s: %d" % (title, kind, len(entries)))
            for key, detail in entries if show_all else entries[:15]:
                line = key if len(key) <= 100 else key[:97] + "..."
                print("    " + line.replace("\n", "\\n") + (("   [" + detail + "]") if detail else ""))
    return not errors


def codes_in(folder):
    return sorted(name[:-5] for name in os.listdir(folder)
                  if name.endswith(".json") and not name.startswith("_") and not name.endswith(".missing.json"))


def main(arguments):
    show_all = "--all" in arguments
    codes = [a for a in arguments if not a.startswith("-")]
    template, _ = load(os.path.join(LANG_DIR, "_template.json"))
    texts = [key for key in template if not key.startswith("_")]
    results = [check(code, LANG_DIR, code, texts, show_all) for code in codes or codes_in(LANG_DIR)]

    folder = os.path.join(ANALYSER_DIR, "lang")
    shown = analyser_texts()
    results += [check("Video Analyser " + code, folder, code, shown, show_all)
                for code in codes_in(folder) if not codes or code in codes]
    return 0 if all(results) else 1


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.exit(main(sys.argv[1:]))
