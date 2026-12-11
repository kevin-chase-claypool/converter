@echo off
setlocal EnableExtensions
cd /d "%~dp0software"

if defined CONVERTER_PYTHON (
  set "PYTHON_EXE=%CONVERTER_PYTHON%"
) else (
  set "PYTHON_EXE=%LOCALAPPDATA%\Programs\Python\Python313\python.exe"
)

if not exist "%PYTHON_EXE%" goto missing_python

for %%I in ("%PYTHON_EXE%") do set "PYTHON_DIR=%%~dpI"
set "PYTHONW_EXE=%PYTHON_DIR%pythonw.exe"
if exist "%PYTHONW_EXE%" (
  set "LAUNCH_EXE=%PYTHONW_EXE%"
) else (
  set "LAUNCH_EXE=%PYTHON_EXE%"
)

"%PYTHON_EXE%" -c "import PySide6" >nul 2>&1
if errorlevel 1 goto missing_pyside

if /I "%CONVERTER_LAUNCH_PROBE%"=="1" (
  echo %PYTHON_EXE%
  echo %LAUNCH_EXE%
  exit /b 0
)

start "" "%LAUNCH_EXE%" qt_svg_to_gcode.pyw
exit /b 0

:missing_python
echo Converter Python was not found at:
echo   %PYTHON_EXE%
echo Set CONVERTER_PYTHON to the Python 3.13 python.exe path.
pause
exit /b 1

:missing_pyside
echo PySide6 is not installed for:
echo   %PYTHON_EXE%
echo Run:
echo   "%PYTHON_EXE%" -m pip install PySide6
pause
exit /b 1
