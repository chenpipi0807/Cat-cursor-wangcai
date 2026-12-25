$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $common = '/nologo','/optimize+','/codepage:65001','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','Desktop.cs','Motion.cs','PetArt.cs','Program.cs','Play.cs','Behavior.cs','Gallery.cs','Audio.cs'
    $proof = Join-Path $env:TEMP ('WangCaiProof-' + [guid]::NewGuid().ToString('N') + '.exe')
    & $compiler /define:PROOF /target:exe "/out:$proof" @common
    if ($LASTEXITCODE) {throw 'Build failed'}
    & $proof --preview
    if ($LASTEXITCODE) {throw 'Preview failed'}
    if ((Resolve-Path -LiteralPath $proof).Path -eq $proof) {Remove-Item -LiteralPath $proof -ErrorAction SilentlyContinue}
    $check = Join-Path $env:TEMP ('WangCaiCheck-' + [guid]::NewGuid().ToString('N') + '.exe')
    & $compiler /target:exe "/out:$check" @common
    if ($LASTEXITCODE) {throw 'Test build failed'}
    & $check --test
    if ($LASTEXITCODE) {throw 'Desktop test failed'}
    if ((Resolve-Path -LiteralPath $check).Path -eq $check) {Remove-Item -LiteralPath $check -ErrorAction SilentlyContinue}
    $out = '/out:' + [char]0x65FA + [char]0x8D22 + '-2.2.exe'
    & $compiler /target:winexe $out @common
    if ($LASTEXITCODE) {throw 'Release failed'}
} finally {Pop-Location}
