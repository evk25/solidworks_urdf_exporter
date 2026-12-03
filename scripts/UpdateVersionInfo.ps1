param (
    [Parameter(Mandatory = $true)]
    [string]$filename
)

$gitCmd = Get-Command git -ErrorAction SilentlyContinue
if (-not $gitCmd -and (Test-Path "C:\Program Files\Git\cmd\git.exe")) {
    $gitCmd = "C:\Program Files\Git\cmd\git.exe"
}

$CommitVersion = "unknown"
if ($gitCmd) {
    try {
        $desc = & $gitCmd describe --tags --long --dirty --always 2>$null
        if ($LASTEXITCODE -eq 0 -and -not [string]::IsNullOrWhiteSpace($desc)) {
            $CommitVersion = $desc.Trim()
        }
    } catch {
        $CommitVersion = "unknown"
    }
}

$parentDir = Split-Path -Path $filename -Parent
if ($parentDir -and -not (Test-Path $parentDir)) {
    New-Item -ItemType Directory -Path $parentDir -Force | Out-Null
}

$FileContent = @"
using System.Reflection;

[assembly: AssemblyInformationalVersion("$CommitVersion")]
"@

Set-Content -Path $filename -Value $FileContent -Encoding UTF8
