# Gemini MCP Manager (Windows)

A desktop GUI for managing Gemini CLI's `settings.json` and its `mcpServers` section.

## Features
- Dark Windows desktop UI built with Python + PySide6.
- Create, edit, clone, and remove MCP server entries.
- HTTP/Streamable HTTP server URLs and custom HTTP headers.
- STDIO command, arguments, working directory, and environment variables.
- Edit other top-level Gemini CLI settings without overwriting the MCP server list.
- Saves a `.bak` backup before overwriting an existing settings file.
- HTTP endpoint reachability check and STDIO command PATH check.
- Activity log and Gemini CLI launch button.

## Requirements
- Windows 10/11
- Python 3.10+ (64-bit recommended)
- Gemini CLI installed if you want to launch it from this app

## Run from source
1. Extract the ZIP.
2. Open PowerShell in the extracted folder.
3. Create a virtual environment (recommended):

   ```powershell
   py -m venv .venv
   .\.venv\Scripts\Activate.ps1
   ```

4. Install dependencies:

   ```powershell
   python -m pip install -r requirements.txt
   ```

5. Run the app:

   ```powershell
   python app.py
   ```

## Default settings path
The app opens:

`%USERPROFILE%\.gemini\settings.json`

Use **File → Open settings.json…** to choose another file.

## Important notes
- The app edits the JSON configuration; it does not replace Gemini CLI or the MCP servers themselves.
- Custom header values are stored as plain text in `settings.json`. Do not share that file if it contains API keys or bearer tokens. Restrict access to your Windows user account.
- Existing settings are backed up to `settings.json.bak` before saving.
- The HTTP test uses a GET request as a simple reachability check. MCP servers may reject GET while still being configured correctly; a successful reachability check is not a full MCP protocol handshake.
- Gemini CLI's configuration schema can change between versions. If your installed version expects `url` instead of `httpUrl`, edit the server and confirm the generated JSON against your installed Gemini CLI documentation. The app currently writes HTTP endpoints using `httpUrl`.
- Review your server entries before connecting. STDIO commands run with your user permissions when launched by Gemini CLI.
