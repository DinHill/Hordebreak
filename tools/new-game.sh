#!/usr/bin/env bash
# Turns a fresh copy of the BaseGameUnity template into a named game.
#
#   bash tools/new-game.sh <CodeName> ["Display Name"]
#
#   CodeName      PascalCase, used for namespaces and assemblies (Hordebreak -> Hordebreak.Runtime)
#   Display Name  the product name players see; defaults to CodeName
#
# It renames the BaseGame assemblies, namespaces, menus and log prefix, sets the product name, gives the
# project a fresh Unity project ID, writes a starter README and CHANGELOG, and then deletes itself.
# Run it once, from the project folder, with the Unity Editor closed. Needs Git Bash (or any bash) and perl.
set -euo pipefail

name="${1:-}"
display="${2:-$name}"

die() { echo "new-game: $*" >&2; exit 1; }

[ -n "$name" ] || die "usage: bash tools/new-game.sh <CodeName> [\"Display Name\"]"
[[ "$name" =~ ^[A-Z][A-Za-z0-9]*$ ]] || die "CodeName must be PascalCase letters and digits, like Hordebreak or SkyForge"
[ "$name" != "BaseGame" ] || die "pick a name other than BaseGame"
[[ "$display" != *'"'* && "$display" != *'\'* && "$display" != *'/'* ]] || die "Display Name cannot contain quotes, \\ or /"
[ -f project.yaml ] && [ -d Assets/_Project ] || die "run this from the project folder (the one with project.yaml)"
[ -f Assets/_Project/Scripts/Runtime/BaseGame.Runtime.asmdef ] || die "this project was already renamed (no BaseGame.Runtime.asmdef)"
[ ! -f Temp/UnityLockfile ] || die "close the Unity Editor first (Temp/UnityLockfile exists)"
command -v perl >/dev/null || die "perl not found (it ships with Git for Windows)"

in_git=false
if git rev-parse --is-inside-work-tree >/dev/null 2>&1; then in_git=true; fi

move() {
  if $in_git && git ls-files --error-unmatch "$1" >/dev/null 2>&1; then git mv "$1" "$2"; else mv "$1" "$2"; fi
}

echo "Renaming BaseGame -> $name (product name: $display)"

# 1. Files and folders named after BaseGame (the three asmdefs and their .meta files).
while IFS= read -r path; do
  dir=$(dirname "$path"); base=$(basename "$path")
  move "$path" "$dir/${base//BaseGame/$name}"
done < <(find Assets -depth -name '*BaseGame*' -not -path '*/Library/*')

# 2. Text: namespaces, assembly names, menus, log prefix, editor pref keys, product name, docs.
#    \bBaseGame\b leaves longer words such as "BaseGameUnity" (the template's name) alone.
files=$(grep -rlIE '\bBaseGame\b|Base Game' Assets/_Project ProjectSettings/ProjectSettings.asset \
  project.yaml CLAUDE.md docs/unity-guide.md 2>/dev/null || true)
if [ -n "$files" ]; then
  NAME="$name" DISPLAY="$display" perl -i -pe 's/Base Game/$ENV{DISPLAY}/g; s/\bBaseGame\b/$ENV{NAME}/g' $files
fi

# 3. A fresh Unity project ID, so this game never shares one with the template or another game.
guid=$(head -c16 /dev/urandom | od -An -tx1 | tr -d ' \n')
perl -i -pe "s/^  productGUID: .*/  productGUID: $guid/" ProjectSettings/ProjectSettings.asset

# 4. Starter README and CHANGELOG for the game (the template's own are replaced).
cat > README.md <<EOF
# $display

A Unity 6.6 game made from the [BaseGameUnity](https://github.com/DinHill/BaseGameUnity) template.

**Status:** v0.0.1, a new project.

## Getting started

1. Install **Unity 6000.6.6f1** (Unity 6.6), Git for Windows (with Git LFS) and Python 3.
2. Run the one-time Git setup in [docs/unity-guide.md](docs/unity-guide.md#git-setup).
3. Open the folder in Unity Hub and press **Play**.
4. Open Claude Code in this folder and run \`/start\`.

## Documentation

- [docs/unity-guide.md](docs/unity-guide.md): folder structure, the service framework, rules and the workflow
- [CHANGELOG.md](CHANGELOG.md): what changed in each version

## License

[MIT](LICENSE) © $(date +%Y) DinHill. The \`.claude/\` tooling is MIT © 2026 Donchitos; see
[THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md).
EOF

cat > CHANGELOG.md <<EOF
# Changelog

All notable changes to $display. Versions follow \`MAJOR.MINOR.PATCH\`.

## 0.0.1: Project created ($(date +%Y-%m-%d))

- Created from the BaseGameUnity template: Unity 6.6, URP, Input System, UI Toolkit, the service bootstrap,
  EditMode tests and Claude Code Game Studios.
EOF

# 5. This script is only for the template.
if $in_git && git ls-files --error-unmatch tools/new-game.sh >/dev/null 2>&1; then git rm -q tools/new-game.sh; else rm -f tools/new-game.sh; fi
rmdir tools 2>/dev/null || true

left=$(grep -rlIE '\bBaseGame\b' Assets/_Project ProjectSettings project.yaml CLAUDE.md 2>/dev/null || true)
[ -z "$left" ] || echo "Note: 'BaseGame' is still mentioned in: $left"

cat <<EOF

Done: this project is now $display ($name.Runtime, $name.Editor, $name.Tests.EditMode).

Next:
  1. Run the Git setup in docs/unity-guide.md (git lfs install, Smart Merge, DinHill identity).
  2. Open the project in Unity Hub; let it import, then press Play.
  3. Commit: git add -A && git commit -m "Create $display from BaseGameUnity"
  4. Open Claude Code here and run /start.
EOF
