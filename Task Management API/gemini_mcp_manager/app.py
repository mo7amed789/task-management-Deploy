from __future__ import annotations

import json
import os
import shutil
import subprocess
import sys
import urllib.error
import urllib.request
from copy import deepcopy
from pathlib import Path
from typing import Any

from PySide6.QtCore import Qt
from PySide6.QtGui import QAction, QFont
from PySide6.QtWidgets import (
    QApplication, QCheckBox, QComboBox, QDialog, QDialogButtonBox,
    QFileDialog, QFormLayout, QFrame, QHBoxLayout, QLabel, QLineEdit,
    QListWidget, QListWidgetItem, QMainWindow, QMessageBox, QPushButton,
    QPlainTextEdit, QSplitter, QStackedWidget, QTableWidget,
    QTableWidgetItem, QTabWidget, QVBoxLayout, QWidget, QHeaderView,
    QAbstractItemView
)

APP_NAME = "Gemini MCP Manager"
DEFAULT_SETTINGS = Path(
    r"C:\Users\mohamed\source\repos\Task Management API\Task Management API\.gemini"
) / "settings.json"


def parse_json_object(text: str, field_name: str) -> dict[str, Any]:
    if not text.strip():
        return {}
    try:
        value = json.loads(text)
    except json.JSONDecodeError as exc:
        raise ValueError(f"{field_name} must be valid JSON: {exc}") from exc
    if not isinstance(value, dict):
        raise ValueError(f"{field_name} must be a JSON object.")
    return value


def server_transport(server: dict[str, Any]) -> str:
    if server.get("httpUrl") or server.get("url"):
        return "HTTP"
    return "STDIO"


def server_summary(server: dict[str, Any]) -> str:
    if server_transport(server) == "HTTP":
        return str(server.get("httpUrl") or server.get("url") or "(missing URL)")
    command = str(server.get("command", "(missing command)"))
    args = server.get("args", [])
    if isinstance(args, list) and args:
        command += " " + " ".join(map(str, args))
    return command


class HeaderTable(QWidget):
    def __init__(self, headers: dict[str, Any] | None = None, parent=None):
        super().__init__(parent)
        layout = QVBoxLayout(self)
        layout.setContentsMargins(0, 0, 0, 0)
        self.table = QTableWidget(0, 2)
        self.table.setHorizontalHeaderLabels(["Header name", "Value"])
        self.table.horizontalHeader().setSectionResizeMode(0, QHeaderView.ResizeMode.ResizeToContents)
        self.table.horizontalHeader().setSectionResizeMode(1, QHeaderView.ResizeMode.Stretch)
        self.table.verticalHeader().setVisible(False)
        self.table.setSelectionBehavior(QAbstractItemView.SelectionBehavior.SelectRows)
        self.table.setMinimumHeight(120)
        layout.addWidget(self.table)
        buttons = QHBoxLayout()
        add_btn = QPushButton("＋ Add header")
        remove_btn = QPushButton("Remove selected")
        add_btn.clicked.connect(self.add_row)
        remove_btn.clicked.connect(self.remove_selected)
        buttons.addWidget(add_btn)
        buttons.addWidget(remove_btn)
        buttons.addStretch()
        layout.addLayout(buttons)
        for key, value in (headers or {}).items():
            self.add_row(str(key), str(value))

    def add_row(self, key="", value=""):
        row = self.table.rowCount()
        self.table.insertRow(row)
        self.table.setItem(row, 0, QTableWidgetItem(key))
        self.table.setItem(row, 1, QTableWidgetItem(value))
        self.table.setCurrentCell(row, 0)

    def remove_selected(self):
        rows = sorted({idx.row() for idx in self.table.selectionModel().selectedRows()}, reverse=True)
        for row in rows:
            self.table.removeRow(row)

    def values(self) -> dict[str, str]:
        result = {}
        for row in range(self.table.rowCount()):
            key_item, value_item = self.table.item(row, 0), self.table.item(row, 1)
            key = key_item.text().strip() if key_item else ""
            value = value_item.text() if value_item else ""
            if key:
                result[key] = value
        return result


class ServerDialog(QDialog):
    def __init__(self, name="", config=None, parent=None):
        super().__init__(parent)
        self.setWindowTitle("MCP server configuration")
        self.setMinimumWidth(650)
        self.resize(760, 690)
        self.original = deepcopy(config or {})
        config = deepcopy(config or {})
        root = QVBoxLayout(self)
        form = QFormLayout()
        self.name_edit = QLineEdit(name)
        self.name_edit.setPlaceholderText("e.g. TASK-Management-API")
        self.transport = QComboBox()
        self.transport.addItems(["HTTP", "STDIO"])
        self.transport.setCurrentText(server_transport(config) if config else "HTTP")
        self.enabled = QCheckBox("Enabled in Gemini CLI")
        self.enabled.setChecked(not config.get("disabled", False))
        form.addRow("Server name", self.name_edit)
        form.addRow("Transport", self.transport)
        form.addRow("", self.enabled)
        root.addLayout(form)

        self.pages = QStackedWidget()
        http_page = QWidget()
        http_form = QFormLayout(http_page)
        self.url_edit = QLineEdit(str(config.get("httpUrl") or config.get("url") or ""))
        self.url_edit.setPlaceholderText("http://localhost:5065/mcp")
        http_form.addRow("Server URL", self.url_edit)
        http_form.addRow("Custom HTTP headers", QLabel("Add headers such as Authorization or X-API-Key. Values are saved in settings.json."))
        self.headers = HeaderTable(config.get("headers", {}) if isinstance(config.get("headers", {}), dict) else {})
        http_form.addRow(self.headers)

        stdio_page = QWidget()
        stdio_form = QFormLayout(stdio_page)
        self.command_edit = QLineEdit(str(config.get("command", "")))
        self.command_edit.setPlaceholderText("e.g. npx")
        self.args_edit = QPlainTextEdit()
        self.args_edit.setPlaceholderText("One argument per line, e.g.\n-y\n@modelcontextprotocol/server-filesystem\nC:\\\\temp")
        args = config.get("args", [])
        self.args_edit.setPlainText("\n".join(map(str, args)) if isinstance(args, list) else "")
        self.cwd_edit = QLineEdit(str(config.get("cwd", "")))
        self.cwd_edit.setPlaceholderText("Optional working directory")
        self.env_edit = QPlainTextEdit()
        self.env_edit.setPlaceholderText('Optional JSON object, e.g. {"API_KEY": "your-value"}')
        env = config.get("env", {})
        self.env_edit.setPlainText(json.dumps(env, indent=2, ensure_ascii=False) if isinstance(env, dict) and env else "")
        stdio_form.addRow("Command", self.command_edit)
        stdio_form.addRow("Arguments", self.args_edit)
        stdio_form.addRow("Working directory", self.cwd_edit)
        stdio_form.addRow("Environment variables (JSON)", self.env_edit)

        self.pages.addWidget(http_page)
        self.pages.addWidget(stdio_page)
        root.addWidget(self.pages)
        self.transport.currentTextChanged.connect(self._transport_changed)
        self._transport_changed(self.transport.currentText())

        note = QLabel("Note: HTTP header values are stored in your Gemini settings file. Avoid sharing that file if it contains secrets.")
        note.setWordWrap(True)
        note.setObjectName("muted")
        root.addWidget(note)

        buttons = QDialogButtonBox(QDialogButtonBox.StandardButton.Save | QDialogButtonBox.StandardButton.Cancel)
        buttons.accepted.connect(self.accept)
        buttons.rejected.connect(self.reject)
        root.addWidget(buttons)

    def _transport_changed(self, value):
        self.pages.setCurrentIndex(0 if value == "HTTP" else 1)

    def get_data(self):
        name = self.name_edit.text().strip()
        if not name:
            raise ValueError("Enter a server name.")
        data = deepcopy(self.original)
        # Remove transport-specific keys before rebuilding them.
        for key in ("command", "args", "env", "cwd", "url", "httpUrl", "headers", "disabled"):
            data.pop(key, None)
        if self.transport.currentText() == "HTTP":
            url = self.url_edit.text().strip()
            if not url.lower().startswith(("http://", "https://")):
                raise ValueError("Enter a valid HTTP or HTTPS URL.")
            data["httpUrl"] = url
            headers = self.headers.values()
            if headers:
                data["headers"] = headers
        else:
            command = self.command_edit.text().strip()
            if not command:
                raise ValueError("Enter a command for the STDIO server.")
            data["command"] = command
            args = [line for line in self.args_edit.toPlainText().splitlines() if line.strip()]
            if args:
                data["args"] = args
            cwd = self.cwd_edit.text().strip()
            if cwd:
                data["cwd"] = cwd
            env = parse_json_object(self.env_edit.toPlainText(), "Environment variables")
            if env:
                data["env"] = env
        if not self.enabled.isChecked():
            data["disabled"] = True
        return name, data


class MainWindow(QMainWindow):
    def __init__(self):
        super().__init__()
        self.setWindowTitle(APP_NAME)
        self.resize(1120, 760)
        self.settings_path = DEFAULT_SETTINGS
        self.settings: dict[str, Any] = {}
        self.servers: dict[str, dict[str, Any]] = {}
        self._build_ui()
        self._load_settings(self.settings_path)

    def _build_ui(self):
        central = QWidget()
        self.setCentralWidget(central)
        outer = QVBoxLayout(central)
        top = QHBoxLayout()
        brand = QLabel("◈  Gemini MCP Manager")
        brand.setObjectName("brand")
        top.addWidget(brand)
        top.addStretch()
        self.path_label = QLabel("")
        self.path_label.setObjectName("muted")
        top.addWidget(self.path_label)
        outer.addLayout(top)

        self.tabs = QTabWidget()
        outer.addWidget(self.tabs, 1)
        self.servers_tab = QWidget()
        self.tabs.addTab(self.servers_tab, "MCP Servers")
        self._build_servers_tab()
        self.settings_tab = QWidget()
        self.tabs.addTab(self.settings_tab, "Gemini Settings")
        self._build_settings_tab()
        self.logs_tab = QWidget()
        self.tabs.addTab(self.logs_tab, "Activity")
        self._build_logs_tab()

        file_menu = self.menuBar().addMenu("File")
        open_action = QAction("Open settings.json…", self)
        open_action.triggered.connect(self._choose_settings)
        file_menu.addAction(open_action)
        reload_action = QAction("Reload from disk", self)
        reload_action.triggered.connect(lambda: self._load_settings(self.settings_path))
        file_menu.addAction(reload_action)
        save_action = QAction("Save settings", self)
        save_action.triggered.connect(self._save_settings)
        file_menu.addAction(save_action)

    def _build_servers_tab(self):
        layout = QHBoxLayout(self.servers_tab)
        split = QSplitter()
        layout.addWidget(split)
        left = QWidget()
        ll = QVBoxLayout(left)
        ll.setContentsMargins(0, 0, 0, 0)
        ll.addWidget(QLabel("Configured servers"))
        self.server_list = QListWidget()
        self.server_list.currentRowChanged.connect(self._show_server)
        ll.addWidget(self.server_list, 1)
        actions = QHBoxLayout()
        add = QPushButton("＋ Add")
        edit = QPushButton("Edit")
        delete = QPushButton("Remove")
        add.clicked.connect(self._add_server)
        edit.clicked.connect(self._edit_server)
        delete.clicked.connect(self._delete_server)
        actions.addWidget(add); actions.addWidget(edit); actions.addWidget(delete)
        ll.addLayout(actions)
        split.addWidget(left)

        right = QWidget()
        rl = QVBoxLayout(right)
        rl.setContentsMargins(12, 0, 0, 0)
        self.detail_title = QLabel("Select a server")
        self.detail_title.setObjectName("sectionTitle")
        rl.addWidget(self.detail_title)
        self.detail_summary = QLabel("Server details will appear here.")
        self.detail_summary.setWordWrap(True)
        self.detail_summary.setObjectName("muted")
        rl.addWidget(self.detail_summary)
        self.detail_json = QPlainTextEdit()
        self.detail_json.setReadOnly(True)
        self.detail_json.setPlaceholderText("Select a server to inspect its configuration.")
        rl.addWidget(self.detail_json, 1)
        btns = QHBoxLayout()
        clone = QPushButton("Clone")
        clone.clicked.connect(self._clone_server)
        test = QPushButton("Test HTTP URL")
        test.clicked.connect(self._test_server)
        open_cli = QPushButton("Launch Gemini CLI")
        open_cli.clicked.connect(self._launch_cli)
        btns.addWidget(clone); btns.addWidget(test); btns.addStretch(); btns.addWidget(open_cli)
        rl.addLayout(btns)
        split.addWidget(right)
        split.setSizes([320, 720])

    def _build_settings_tab(self):
        layout = QVBoxLayout(self.settings_tab)
        intro = QLabel("Edit other top-level Gemini CLI settings. The MCP server list is managed on the MCP Servers tab.")
        intro.setWordWrap(True)
        intro.setObjectName("muted")
        layout.addWidget(intro)
        self.settings_json = QPlainTextEdit()
        self.settings_json.setPlaceholderText('{"theme": "Default"}')
        layout.addWidget(self.settings_json, 1)
        row = QHBoxLayout()
        refresh = QPushButton("Refresh editor")
        refresh.clicked.connect(self._refresh_settings_editor)
        save = QPushButton("Validate & Save")
        save.clicked.connect(self._save_settings)
        row.addWidget(refresh); row.addStretch(); row.addWidget(save)
        layout.addLayout(row)

    def _build_logs_tab(self):
        layout = QVBoxLayout(self.logs_tab)
        self.log_view = QPlainTextEdit()
        self.log_view.setReadOnly(True)
        layout.addWidget(self.log_view)
        clear = QPushButton("Clear activity")
        clear.clicked.connect(self.log_view.clear)
        layout.addWidget(clear, alignment=Qt.AlignmentFlag.AlignRight)

    def _log(self, message):
        self.log_view.appendPlainText(message)

    def _load_settings(self, path: Path):
        self.settings_path = Path(path)
        try:
            if self.settings_path.exists():
                data = json.loads(self.settings_path.read_text(encoding="utf-8"))
                if not isinstance(data, dict):
                    raise ValueError("The settings file root must be a JSON object.")
            else:
                data = {}
            self.settings = data
            servers = data.get("mcpServers", {})
            if not isinstance(servers, dict):
                raise ValueError('"mcpServers" must be a JSON object in settings.json.')
            self.servers = {str(k): v for k, v in servers.items() if isinstance(v, dict)}
            self.path_label.setText(str(self.settings_path))
            self._refresh_server_list()
            self._refresh_settings_editor()
            self._log(f"Loaded settings: {self.settings_path}")
        except Exception as exc:
            QMessageBox.critical(self, "Could not load settings", str(exc))
            self._log(f"ERROR loading settings: {exc}")

    def _choose_settings(self):
        path, _ = QFileDialog.getOpenFileName(self, "Choose Gemini settings.json", str(self.settings_path.parent), "JSON files (*.json);;All files (*)")
        if path:
            self._load_settings(Path(path))

    def _refresh_server_list(self, select_name=None):
        self.server_list.blockSignals(True)
        self.server_list.clear()
        for name, config in self.servers.items():
            transport = server_transport(config)
            disabled = config.get("disabled", False)
            suffix = "  • disabled" if disabled else ""
            item = QListWidgetItem(f"{name}   [{transport}]{suffix}")
            item.setData(Qt.ItemDataRole.UserRole, name)
            self.server_list.addItem(item)
        self.server_list.blockSignals(False)
        if select_name:
            for i in range(self.server_list.count()):
                if self.server_list.item(i).data(Qt.ItemDataRole.UserRole) == select_name:
                    self.server_list.setCurrentRow(i)
                    return
        if self.server_list.count():
            self.server_list.setCurrentRow(0)
        else:
            self.detail_title.setText("No MCP servers configured")
            self.detail_summary.setText("Click Add to create your first server.")
            self.detail_json.clear()

    def _selected_name(self):
        item = self.server_list.currentItem()
        return item.data(Qt.ItemDataRole.UserRole) if item else None

    def _show_server(self, _row):
        name = self._selected_name()
        if not name or name not in self.servers:
            return
        config = self.servers[name]
        self.detail_title.setText(name)
        self.detail_summary.setText(f"{server_transport(config)}  •  {server_summary(config)}")
        self.detail_json.setPlainText(json.dumps(config, indent=2, ensure_ascii=False))

    def _add_server(self):
        dialog = ServerDialog(parent=self)
        if dialog.exec() == QDialog.DialogCode.Accepted:
            try:
                name, data = dialog.get_data()
                if name in self.servers:
                    raise ValueError("A server with that name already exists.")
                self.servers[name] = data
                self._refresh_server_list(name)
                self._save_settings()
            except ValueError as exc:
                QMessageBox.warning(self, "Invalid server", str(exc))

    def _edit_server(self):
        name = self._selected_name()
        if not name:
            return
        dialog = ServerDialog(name, self.servers[name], self)
        if dialog.exec() == QDialog.DialogCode.Accepted:
            try:
                new_name, data = dialog.get_data()
                if new_name != name and new_name in self.servers:
                    raise ValueError("A server with that name already exists.")
                updated = {}
                for old_name, old_data in self.servers.items():
                    if old_name == name:
                        updated[new_name] = data
                    else:
                        updated[old_name] = old_data
                self.servers = updated
                self._refresh_server_list(new_name)
                self._save_settings()
            except ValueError as exc:
                QMessageBox.warning(self, "Invalid server", str(exc))

    def _delete_server(self):
        name = self._selected_name()
        if not name:
            return
        answer = QMessageBox.question(self, "Remove server", f"Remove '{name}' from Gemini settings?")
        if answer == QMessageBox.StandardButton.Yes:
            self.servers.pop(name, None)
            self._refresh_server_list()
            self._save_settings()
            self._log(f"Removed server: {name}")

    def _clone_server(self):
        name = self._selected_name()
        if not name:
            return
        base = f"{name}-copy"
        new_name, n = base, 2
        while new_name in self.servers:
            new_name, n = f"{base}-{n}", n + 1
        self.servers[new_name] = deepcopy(self.servers[name])
        self._refresh_server_list(new_name)
        self._save_settings()
        self._log(f"Cloned {name} as {new_name}")

    def _refresh_settings_editor(self):
        other = deepcopy(self.settings)
        other.pop("mcpServers", None)
        self.settings_json.setPlainText(json.dumps(other, indent=2, ensure_ascii=False))

    def _save_settings(self):
        try:
            other = parse_json_object(self.settings_json.toPlainText(), "Gemini settings")
            merged = deepcopy(other)
            merged["mcpServers"] = deepcopy(self.servers)
            self.settings_path.parent.mkdir(parents=True, exist_ok=True)
            if self.settings_path.exists():
                backup = self.settings_path.with_suffix(self.settings_path.suffix + ".bak")
                shutil.copy2(self.settings_path, backup)
                self._log(f"Backup created: {backup}")
            temp = self.settings_path.with_suffix(self.settings_path.suffix + ".tmp")
            temp.write_text(json.dumps(merged, indent=2, ensure_ascii=False) + "\n", encoding="utf-8")
            temp.replace(self.settings_path)
            self.settings = merged
            self.path_label.setText(str(self.settings_path))
            self._log(f"Saved settings: {self.settings_path}")
            QMessageBox.information(self, "Saved", f"Gemini settings saved successfully.\n\n{self.settings_path}")
        except Exception as exc:
            QMessageBox.critical(self, "Save failed", str(exc))
            self._log(f"ERROR saving settings: {exc}")

    def _test_server(self):
        name = self._selected_name()
        if not name:
            return
        config = self.servers[name]
        url = config.get("httpUrl") or config.get("url")
        if not url:
            QMessageBox.information(self, "HTTP test", "This is a STDIO server. The app can validate its command, but this button tests HTTP URLs only.")
            command = str(config.get("command", ""))
            found = shutil.which(command) if command else None
            QMessageBox.information(self, "STDIO command check", f"Command: {command}\nFound on PATH: {'Yes' if found else 'No'}")
            return
        headers = config.get("headers", {})
        request = urllib.request.Request(url, headers=headers if isinstance(headers, dict) else {}, method="GET")
        try:
            with urllib.request.urlopen(request, timeout=5) as response:
                QMessageBox.information(self, "HTTP endpoint test", f"Connected to URL.\nHTTP status: {response.status}\n\nNote: an MCP endpoint may reject GET even when the server is configured correctly.")
                self._log(f"HTTP test {name}: status {response.status}")
        except urllib.error.HTTPError as exc:
            # HTTP errors still prove the host answered.
            QMessageBox.information(self, "HTTP endpoint responded", f"The server responded with HTTP {exc.code}.\n\nThis does not prove the MCP initialize handshake will succeed.")
            self._log(f"HTTP test {name}: HTTP {exc.code}")
        except Exception as exc:
            QMessageBox.warning(self, "HTTP test failed", f"Could not reach the endpoint:\n{exc}")
            self._log(f"HTTP test {name} failed: {exc}")

    def _launch_cli(self):
        exe = shutil.which("gemini")
        if not exe:
            QMessageBox.warning(self, "Gemini CLI not found", "Could not find 'gemini' on PATH. Install Gemini CLI or launch it from a terminal where it is available.")
            return
        try:
            if os.name == "nt":
                subprocess.Popen(["cmd.exe", "/k", "gemini"], creationflags=subprocess.CREATE_NEW_CONSOLE)
            else:
                subprocess.Popen([exe])
            self._log("Launched Gemini CLI.")
        except Exception as exc:
            QMessageBox.warning(self, "Could not launch Gemini CLI", str(exc))


def apply_style(app):
    app.setStyle("Fusion")
    app.setFont(QFont("Segoe UI", 10))
    app.setStyleSheet("""
        QMainWindow, QWidget { background: #17191f; color: #e7eaf0; }
        QMenuBar, QMenu { background: #20232b; color: #e7eaf0; }
        QMenuBar::item:selected, QMenu::item:selected { background: #343a49; }
        QTabWidget::pane { border: 1px solid #353a46; border-radius: 8px; top: -1px; }
        QTabBar::tab { background: #20232b; padding: 11px 20px; margin-right: 4px; border-top-left-radius: 6px; border-top-right-radius: 6px; }
        QTabBar::tab:selected { background: #31384a; color: #ffffff; }
        QPushButton { background: #2d3546; border: 1px solid #414a5f; padding: 8px 13px; border-radius: 6px; }
        QPushButton:hover { background: #3b465e; }
        QPushButton:pressed { background: #242a37; }
        QLineEdit, QPlainTextEdit, QComboBox, QListWidget, QTableWidget { background: #101217; border: 1px solid #363c49; border-radius: 5px; padding: 6px; selection-background-color: #3f5eaa; }
        QComboBox QAbstractItemView { background: #20232b; selection-background-color: #3f5eaa; }
        QHeaderView::section { background: #272c37; padding: 7px; border: 0; }
        QTableWidget { gridline-color: #303643; }
        QLabel#brand { font-size: 19px; font-weight: 700; padding: 8px 0; color: #f3f5fa; }
        QLabel#sectionTitle { font-size: 17px; font-weight: 700; padding: 6px 0; }
        QLabel#muted { color: #9ca6b8; }
        QCheckBox { spacing: 8px; }
        QSplitter::handle { background: #292e39; width: 2px; }
        QStatusBar { background: #20232b; }
    """)


def main():
    app = QApplication(sys.argv)
    app.setApplicationName(APP_NAME)
    apply_style(app)
    window = MainWindow()
    window.show()
    sys.exit(app.exec())


if __name__ == "__main__":
    main()
