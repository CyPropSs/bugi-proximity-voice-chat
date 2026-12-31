@echo off
rem Windows'un icinde gelen derleyiciyi kullanir, bir sey kurmak gerekmez.
cd /d "%~dp0"
"%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /target:winexe /optimize+ /win32icon:simge.ico /out:BugiProximityVoice.exe /r:System.Web.Extensions.dll /r:System.Security.dll /resource:model\enroll.onnx,enroll.onnx /resource:model\chunk_int8.onnx,chunk_int8.onnx Kopru.cs Cs2.cs Yon.cs Pencere.cs Ayir.cs Model.cs
