$ErrorActionPreference = 'Stop'
$temp = New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) ([Guid]::NewGuid()))
try {
    $sources = foreach ($name in 'roblox-jump', 'screen-blind') {
        $script = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot "$name.ps1")
        $source = [regex]::Match($script, "(?ms)^Add-Type[^\r\n]*@'\r?\n(.+?)^'@")
        if (!$source.Success) { throw "Missing C# source in $name.ps1" }
        $file = Join-Path $temp.FullName "$name.cs"
        [IO.File]::WriteAllText($file, $source.Groups[1].Value)
        $file
    }
    $exe = Join-Path $PSScriptRoot 'RobloxTools.exe'
    & "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /codepage:65001 "/out:$exe" $sources (Join-Path $PSScriptRoot 'RobloxTools.cs')
    if ($LASTEXITCODE) { throw 'Build failed' }
} finally {
    Get-ChildItem -LiteralPath $temp.FullName -File | Remove-Item
    Remove-Item -LiteralPath $temp.FullName
}
