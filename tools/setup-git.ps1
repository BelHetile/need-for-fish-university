param([string]$MergeTool = "")

$ErrorActionPreference = "Stop"
Set-Location (git rev-parse --show-toplevel)

git lfs install --local
git lfs pull

git config --local core.autocrlf input
git config --local core.ignorecase false
git config --local core.longpaths true
git config --local pull.rebase true

if (-not $MergeTool) {
    $found = Get-ChildItem "C:\Program Files\Unity\Hub\Editor\*\Editor\Data\Tools\UnityYAMLMerge.exe" -ErrorAction SilentlyContinue |
        Sort-Object { [version](($_.FullName -split '\\')[5] -replace '[^\d\.].*$', '') } |
        Select-Object -Last 1
    if ($found) { $MergeTool = $found.FullName }
}

if ($MergeTool -and (Test-Path $MergeTool)) {
    $tool = $MergeTool -replace '\\', '/'
    git config --local merge.unityyamlmerge.name "Unity SmartMerge"
    git config --local merge.unityyamlmerge.driver "'$tool' merge -p %O %B %A %A"
    git config --local merge.unityyamlmerge.recursive binary
    Write-Host "UnityYAMLMerge: $MergeTool"
} else {
    Write-Host "UnityYAMLMerge not found - scenes/prefabs will use the default text merge."
    Write-Host "Re-run with -MergeTool once Unity is installed."
}

Write-Host "Done."
