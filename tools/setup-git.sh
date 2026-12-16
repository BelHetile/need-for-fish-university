#!/usr/bin/env bash
set -euo pipefail

cd "$(git rev-parse --show-toplevel)"

git lfs install --local
git lfs pull

git config --local core.autocrlf input
git config --local core.ignorecase false
git config --local pull.rebase true

merge_tool="${1:-}"
if [[ -z "$merge_tool" ]]; then
    merge_tool="$(ls -d /Applications/Unity/Hub/Editor/*/Unity.app/Contents/Tools/UnityYAMLMerge 2>/dev/null | sort -V | tail -n 1 || true)"
fi

if [[ -n "$merge_tool" && -x "$merge_tool" ]]; then
    git config --local merge.unityyamlmerge.name "Unity SmartMerge"
    git config --local merge.unityyamlmerge.driver "'$merge_tool' merge -p %O %B %A %A"
    git config --local merge.unityyamlmerge.recursive binary
    echo "UnityYAMLMerge: $merge_tool"
else
    echo "UnityYAMLMerge not found - scenes/prefabs will use the default text merge."
    echo "Re-run with the path once Unity is installed."
fi

echo "Done."
