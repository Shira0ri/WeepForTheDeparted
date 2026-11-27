$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [System.Text.UTF8Encoding]::new($false)
$OutputEncoding = [System.Text.UTF8Encoding]::new($false)

$weepDir  = "G:\GitRepos\WeepForTheDeparted"
$bladeDir = "G:\GitRepos\Now I Am Become Blade"
$prompts  = @(
    "$weepDir\.codex-prompts\01-audit.md",
    "$weepDir\.codex-prompts\02-visuals.md",
    "$weepDir\.codex-prompts\03-debuffs.md",
    "$weepDir\.codex-prompts\04-mp.md"
)

Set-Location $weepDir

foreach ($promptFile in $prompts) {
    $name    = [System.IO.Path]::GetFileNameWithoutExtension($promptFile)
    $logFile = "$weepDir\.codex-prompts\$name.out.md"
    Write-Host "`n=== Starting $name ===" -ForegroundColor Cyan

    Get-Content -Raw -Encoding UTF8 $promptFile | codex exec `
        --trust `
        --approve-for-me `
        --add-dir $bladeDir `
        -o $logFile `
        -

    if ($LASTEXITCODE -ne 0) {
        throw "Codex failed on $name (exit code $LASTEXITCODE). Stopping pipeline."
    }

    foreach ($repo in @($weepDir, $bladeDir)) {
        Push-Location $repo
        if (git status --porcelain) {
            git add -A
            git commit -m "chore(codex): complete $name"
        }
        Pop-Location
    }

    Write-Host "=== Completed $name (summary: $logFile) ===" -ForegroundColor Green
}