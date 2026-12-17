@echo off
rem Builds AICleaner.exe with the C# compiler that ships with Windows, then runs the self-test.
set FW=%WINDIR%\Microsoft.NET\Framework64\v4.0.30319
"%FW%\csc.exe" /nologo /target:winexe /optimize /platform:x64 /out:AICleaner.exe /lib:"%FW%\WPF" /r:PresentationFramework.dll,PresentationCore.dll,WindowsBase.dll,System.Xaml.dll src\AICleaner.cs || exit /b 1
start /wait "" AICleaner.exe --selftest
if errorlevel 1 (echo SELFTEST FAILED at check %errorlevel% & exit /b 1)
echo Built AICleaner.exe - self-test passed
