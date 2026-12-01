@echo off
cd /d "%~dp0"
py -3 app.py
if errorlevel 1 (
  echo.
  echo The app did not start. Install dependencies with: py -m pip install -r requirements.txt
  pause
)
