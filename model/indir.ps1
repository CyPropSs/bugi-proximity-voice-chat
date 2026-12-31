# Ses ayirma modelini (VoxLock, Apache-2.0, 74 MB) sabit surumden indirir, ozeti tutmazsa kullanmaz. derle.bat cagirir.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
$ozet = @{
    'enroll.onnx'     = '81f305c9b7a32f13d1401f53bb4c6301826a607c9e807e60912f36ef1b9fae29'
    'chunk_int8.onnx' = 'c50ffdc8d723fd4f91cb08889f3d0143491f95967b705f35c444a0b4afe88172'
}
foreach ($ad in $ozet.Keys) {
    $hedef = Join-Path $PSScriptRoot $ad
    if (-not (Test-Path $hedef)) {
        Write-Host "$ad indiriliyor"
        Invoke-WebRequest -UseBasicParsing "https://huggingface.co/arbazsiddiqui/voxlock/resolve/2413b292bc2c337bfc19a9802aaf3e011e68e9c4/onnx/v2/$ad" -OutFile "$hedef.yarim"
        Move-Item "$hedef.yarim" $hedef
    }
    if ((Get-FileHash $hedef -Algorithm SHA256).Hash -ne $ozet[$ad]) { Remove-Item $hedef; throw "$ad bozuk indi, yeniden dene" }
}
