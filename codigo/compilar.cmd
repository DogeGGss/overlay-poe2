@echo off
rem Compila la app con el compilador que ya trae Windows.
cd /d "%~dp0"
set F=C:\Windows\Microsoft.NET\Framework64\v4.0.30319
%F%\csc.exe /nologo /codepage:65001 /target:winexe /platform:x64 /optimize+ /win32manifest:app.manifest /win32icon:app.ico /resource:estilo.xaml,estilo.xaml /lib:%F%\WPF /r:WindowsBase.dll /r:PresentationCore.dll /r:PresentationFramework.dll /r:System.Xaml.dll /r:System.Web.Extensions.dll /r:System.Security.dll /r:UIAutomationTypes.dll /out:"..\OverlayPoE2.exe" App.cs Ventana.cs Mini.cs Interfaz.cs Fotos.cs Arbol.cs Estado.cs Datos.cs Motor.cs Actualizador.cs || exit /b 1
copy /y puente.lua ..\motor\puente.lua >nul
echo Listo
