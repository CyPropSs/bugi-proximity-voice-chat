@echo off
rem Windows'un icinde gelen derleyiciyi kullanir, bir sey kurmak gerekmez. Ilk seferde ses ayirma modelini indirir (74 MB).
cd /d "%~dp0"
powershell -NoProfile -ExecutionPolicy Bypass -File model\indir.ps1 || exit /b 1
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:simge.ico /out:BugiProximityVoice.exe /r:System.Web.Extensions.dll /r:System.Security.dll /resource:model\enroll.onnx,enroll.onnx /resource:model\chunk_int8.onnx,chunk_int8.onnx /resource:model\LICENSE,VoxLock-LICENSE.txt /resource:model\NOTICE,VoxLock-NOTICE.txt Kopru.cs Cs2.cs Yon.cs Pencere.cs Ayir.cs Model.cs
