@echo off
rem Builds WhoAteMyDisk.exe with the C# compiler that ships with Windows. Tests: dotnet test tests\WhoAteMyDisk.Tests
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /target:winexe /optimize /platform:x64 /out:WhoAteMyDisk.exe /win32icon:assets\app.ico /resource:assets\mascot.png,mascot.png /resource:assets\qr.png,qr.png /resource:assets\fonts\NotoSansThai-Regular.ttf,font.NotoSansThai-Regular.ttf /resource:assets\fonts\NotoSansThai-SemiBold.ttf,font.NotoSansThai-SemiBold.ttf /resource:lang\en.txt,lang.en.txt /resource:lang\th.txt,lang.th.txt /lib:"%FW%\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll,System.Web.Extensions.dll src\WhoAteMyDisk.cs || exit /b 1
echo Built WhoAteMyDisk.exe
