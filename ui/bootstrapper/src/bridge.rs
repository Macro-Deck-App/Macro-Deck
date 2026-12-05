use std::borrow::Cow;

use serde::{Deserialize, Serialize};
use tauri::ipc::{InvokeBody, Request};
use tauri::{AppHandle, Emitter, Manager};
use tauri_plugin_dialog::{DialogExt, FilePath};

use crate::backup_download;
use crate::external_url;
use crate::host;
use crate::localization::{self, keys};
use crate::logging;
use crate::updater;
use crate::window;

pub const AUTOSTART_ARG: &str = "--autostart";

pub const MINIMIZED_ARG: &str = "--minimized";

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
pub struct ShellInfo {
    pub shell_version: String,
    pub tauri_version: String,
    pub webview_version: Option<String>,
}

#[derive(Deserialize, Default)]
#[serde(rename_all = "camelCase", default)]
pub struct OpenDialogOptions {
    pub directory: Option<bool>,
    pub extensions: Option<Vec<String>>,
}

const SAVE_FILE_NAME_HEADER: &str = "x-macrodeck-file-name";
const SAVE_FILE_EXTENSIONS_HEADER: &str = "x-macrodeck-extensions";

const SAVE_FILE_FALLBACK_NAME: &str = "export";

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
pub struct SaveFileResult {
    pub saved: bool,
    pub canceled: bool,
    pub unavailable: bool,
    pub path: Option<String>,
    pub error: Option<String>,
}

impl SaveFileResult {
    fn canceled() -> Self {
        Self {
            saved: false,
            canceled: true,
            unavailable: false,
            path: None,
            error: None,
        }
    }

    fn saved(path: String) -> Self {
        Self {
            saved: true,
            canceled: false,
            unavailable: false,
            path: Some(path),
            error: None,
        }
    }

    fn failed(error: String) -> Self {
        Self {
            saved: false,
            canceled: false,
            unavailable: false,
            path: None,
            error: Some(error),
        }
    }

    fn unavailable() -> Self {
        Self {
            saved: false,
            canceled: false,
            unavailable: true,
            path: None,
            error: None,
        }
    }
}

#[derive(Deserialize, Default)]
#[serde(rename_all = "camelCase", default)]
pub struct SaveBackupOptions {
    pub backup_id: String,
    pub file_name: Option<String>,
}

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
pub struct CursorPosition {
    pub x: i32,
    pub y: i32,
}

#[derive(Serialize, Clone)]
#[serde(rename_all = "camelCase")]
pub struct DroppedPath {
    pub path: String,
    pub directory: bool,
}

#[derive(Serialize, Clone)]
#[serde(rename_all = "camelCase")]
pub struct FileDropPayload {
    pub kind: &'static str,
    pub paths: Vec<DroppedPath>,
    pub x: f64,
    pub y: f64,
}

pub const FILE_DROP_EVENT: &str = "file-drop";

static CURSOR_ERROR_LOGGED: std::sync::atomic::AtomicBool =
    std::sync::atomic::AtomicBool::new(false);

#[derive(Clone, Copy, Default)]
pub struct LaunchContext {
    pub packaged: bool,
    pub link: bool,
    pub pending_work: bool,
    pub window_requested: bool,
    pub relaunched: bool,
    pub launch_flags: bool,
    pub stored: Option<bool>,
}

pub fn starts_hidden(launch: LaunchContext) -> bool {
    if !launch.packaged || launch.link || launch.pending_work || launch.window_requested {
        return false;
    }
    // A relaunch restores the session it replaces: hidden only when it was itself a hidden autostart.
    if launch.relaunched {
        return launch.launch_flags;
    }
    launch.stored.unwrap_or(launch.launch_flags)
}

pub fn should_start_hidden(app: &AppHandle) -> bool {
    let arguments = crate::deep_links::launch_arguments();
    let launch_flags = has_launch_flags(arguments.iter().cloned());
    let mut stored = crate::start_minimized::stored(app);
    if crate::start_minimized::adopted_from_launch_flags(stored, launch_flags) {
        match crate::start_minimized::store(app, true) {
            Ok(()) => stored = Some(true),
            Err(error) => logging::warn(&format!(
                "[startup] could not store the start minimized preference: {error}"
            )),
        }
    }
    starts_hidden(LaunchContext {
        packaged: host::is_packaged(),
        link: crate::deep_links::is_link_invocation(&arguments),
        pending_work: crate::opened_files::has_pending(app) || crate::deep_links::has_pending(app),
        window_requested: window::window_requested_before_ready(),
        relaunched: std::env::var_os(host::RELAUNCH_MARKER_ENVIRONMENT_VARIABLE).is_some()
            || arguments
                .iter()
                .any(|arg| arg == crate::quit_after_update::RELAUNCH_ARG),
        launch_flags,
        stored,
    })
}

pub fn has_launch_flags(args: impl Iterator<Item = String>) -> bool {
    let mut autostart = false;
    let mut minimized = false;
    for arg in args {
        autostart |= arg == AUTOSTART_ARG;
        minimized |= arg == MINIMIZED_ARG;
    }
    autostart && minimized
}

#[tauri::command]
pub fn get_host_port() -> Option<u16> {
    host::current_port()
}

#[tauri::command]
pub fn reauthenticate(app: AppHandle) {
    let handle = app.clone();
    window::dispatch_to_main_thread(&app, "re-authenticate the main window", move || {
        window::reload_main_window(&handle)
    });
}

#[tauri::command]
pub fn report_ui_connection(report: crate::ui_connection_log::UiConnectionReport) {
    crate::ui_connection_log::record(&report);
}

#[tauri::command]
pub fn get_shell_info(app: AppHandle) -> ShellInfo {
    ShellInfo {
        // Not package_info().version: on a beta RPM that is the mapped version,
        // which would make Settings -> About show a different shell version
        // than the host, and poison it in bug reports (issue #271).
        shell_version: updater::current_version(&app),
        tauri_version: tauri::VERSION.to_string(),
        webview_version: tauri::webview_version().ok(),
    }
}

#[tauri::command]
pub fn get_cursor_position(app: AppHandle) -> Option<CursorPosition> {
    match app.cursor_position() {
        Ok(position) => Some(CursorPosition {
            x: position.x.round() as i32,
            y: position.y.round() as i32,
        }),
        Err(error) => {
            // Logged once: the UI samples this on a timer, and a platform that
            // cannot report the cursor fails every single tick.
            if !CURSOR_ERROR_LOGGED.swap(true, std::sync::atomic::Ordering::Relaxed) {
                logging::error(&format!("[bridge] could not read cursor position: {error}"));
            }
            None
        }
    }
}

#[tauri::command]
pub fn open_external(app: AppHandle, url: String) -> bool {
    if !is_external_url(&url) {
        return false;
    }
    external_url::open(&app, &url).is_ok()
}

fn is_external_url(url: &str) -> bool {
    url.parse::<tauri::Url>()
        .is_ok_and(|parsed| matches!(parsed.scheme(), "http" | "https" | "mailto"))
}

#[tauri::command]
pub async fn show_open_dialog(app: AppHandle, options: OpenDialogOptions) -> Option<String> {
    let directory = options.directory.unwrap_or(false);
    let extensions = options.extensions.unwrap_or_default();

    // Picking a file on Windows goes through our own dialog: the shell rejects app execution
    // aliases unless FOS_NOVALIDATE is set, and rfd exposes no way to set it (issue #864).
    #[cfg(windows)]
    if !directory {
        let parent = app
            .get_webview_window(window::MAIN_WINDOW)
            .and_then(|window| window.hwnd().ok())
            .map(|hwnd| hwnd.0 as isize);
        let label = localization::t(keys::FILES_OPEN_DIALOG_FILTER);
        // The dialog is modal and blocks its thread for as long as it is open, which must not be
        // a runtime worker other commands are waiting on.
        return tauri::async_runtime::spawn_blocking(move || {
            crate::windows_file_dialog::pick_file(parent, label, extensions)
        })
        .await
        .ok()
        .flatten()
        .map(|path| plain_path(&path.display().to_string()));
    }

    let mut dialog = app.dialog().file();
    if let Some(window) = app.get_webview_window(window::MAIN_WINDOW) {
        dialog = dialog.set_parent(&window);
    }
    if !directory && !extensions.is_empty() {
        let filters: Vec<&str> = extensions.iter().map(String::as_str).collect();
        dialog = dialog.add_filter(localization::t(keys::FILES_OPEN_DIALOG_FILTER), &filters);
    }

    let (tx, mut rx) = tauri::async_runtime::channel(1);
    let respond = move |path: Option<FilePath>| {
        let _ = tx.try_send(path);
    };
    if directory {
        dialog.pick_folder(respond);
    } else {
        dialog.pick_file(respond);
    }

    rx.recv()
        .await
        .flatten()
        .and_then(|path| path.into_path().ok())
        .map(|path| path.display().to_string())
}

#[tauri::command]
pub async fn pick_screen_color(app: AppHandle) -> Option<String> {
    #[cfg(windows)]
    {
        logging::info(
            "[bridge] webview eyedropper refused, opening the native screen color picker",
        );
        let picked = tauri::async_runtime::spawn_blocking(crate::windows_screen_color::pick)
            .await
            .ok()
            .flatten();
        if let Some(window) = app.get_webview_window(window::MAIN_WINDOW) {
            let _ = window.set_focus();
        }
        picked
    }

    #[cfg(not(windows))]
    {
        let _ = app;
        None
    }
}

// The postMessage IPC fallback cannot carry binary, so Tauri sends the bytes as a JSON number array.
fn save_file_bytes(body: &InvokeBody) -> Option<Cow<'_, [u8]>> {
    match body {
        InvokeBody::Raw(data) => Some(Cow::Borrowed(data)),
        InvokeBody::Json(serde_json::Value::Array(values)) => values
            .iter()
            .map(|value| value.as_u64().and_then(|byte| u8::try_from(byte).ok()))
            .collect::<Option<Vec<u8>>>()
            .map(Cow::Owned),
        InvokeBody::Json(_) => None,
    }
}

#[tauri::command]
pub async fn save_file(app: AppHandle, request: Request<'_>) -> Result<SaveFileResult, String> {
    let Some(data) = save_file_bytes(request.body()) else {
        return Err("save_file expects a raw request body".to_string());
    };

    let headers = request.headers();
    let file_name = headers
        .get(SAVE_FILE_NAME_HEADER)
        .and_then(|value| value.to_str().ok())
        .map(sanitize_save_file_name)
        .unwrap_or_else(|| SAVE_FILE_FALLBACK_NAME.to_string());
    let extensions = headers
        .get(SAVE_FILE_EXTENSIONS_HEADER)
        .and_then(|value| value.to_str().ok())
        .map(parse_save_file_extensions)
        .unwrap_or_default();

    let Some(path) = pick_save_path(&app, &file_name, None, &extensions).await else {
        return Ok(SaveFileResult::canceled());
    };

    match std::fs::write(&path, &*data) {
        Ok(()) => Ok(SaveFileResult::saved(path.display().to_string())),
        Err(error) => {
            logging::error(&format!(
                "[bridge] could not write {}: {error}",
                path.display()
            ));
            Ok(SaveFileResult::failed(error.to_string()))
        }
    }
}

async fn pick_save_path(
    app: &AppHandle,
    file_name: &str,
    directory: Option<&std::path::Path>,
    extensions: &[String],
) -> Option<std::path::PathBuf> {
    let mut dialog = app.dialog().file().set_file_name(file_name);
    if let Some(window) = app.get_webview_window(window::MAIN_WINDOW) {
        dialog = dialog.set_parent(&window);
    }
    if let Some(directory) = directory {
        dialog = dialog.set_directory(directory);
    }
    if !extensions.is_empty() {
        let filters: Vec<&str> = extensions.iter().map(String::as_str).collect();
        dialog = dialog.add_filter("Macro Deck", &filters);
    }

    let (tx, mut rx) = tauri::async_runtime::channel(1);
    dialog.save_file(move |path: Option<FilePath>| {
        let _ = tx.try_send(path);
    });

    rx.recv()
        .await
        .flatten()
        .and_then(|path| path.into_path().ok())
}

#[tauri::command]
pub async fn save_backup(app: AppHandle, options: SaveBackupOptions) -> SaveFileResult {
    let port = {
        let state = app.state::<std::sync::Arc<host::HostState>>();
        backup_download::select_download_port(
            host::is_packaged(),
            state.ui_port(),
            host::current_port(),
        )
    };
    let Some(port) = port else {
        return SaveFileResult::unavailable();
    };
    if !backup_download::is_backup_id(&options.backup_id) {
        return SaveFileResult::failed("not a backup id".to_string());
    }

    let extensions = vec![backup_download::BACKUP_EXTENSION.to_string()];
    let mut file_name = backup_download::default_file_name(&sanitize_save_file_name(
        options.file_name.as_deref().unwrap_or_default(),
    ));
    let mut directory: Option<std::path::PathBuf> = None;
    let path = loop {
        let Some(chosen) =
            pick_save_path(&app, &file_name, directory.as_deref(), &extensions).await
        else {
            return SaveFileResult::canceled();
        };
        let (path, appended) =
            backup_download::with_extension(chosen, backup_download::BACKUP_EXTENSION);
        // Some dialogs do not add the extension; the name it now carries was never confirmed there.
        if appended && path.exists() {
            file_name = path
                .file_name()
                .map(|name| name.to_string_lossy().into_owned())
                .unwrap_or_default();
            directory = path.parent().map(std::path::Path::to_path_buf);
            continue;
        }
        break path;
    };

    match backup_download::download_to(port, &options.backup_id, &path).await {
        Ok(()) => SaveFileResult::saved(path.display().to_string()),
        Err(error) => {
            logging::error(&format!(
                "[bridge] could not save backup to {}: {error}",
                path.display()
            ));
            SaveFileResult::failed(error)
        }
    }
}

pub fn sanitize_save_file_name(raw: &str) -> String {
    let decoded = percent_encoding::percent_decode_str(raw).decode_utf8_lossy();
    let name = decoded
        .rsplit(['/', '\\'])
        .next()
        .unwrap_or_default()
        .trim();
    if name.is_empty() || name == "." || name == ".." {
        return SAVE_FILE_FALLBACK_NAME.to_string();
    }
    name.to_string()
}

pub fn parse_save_file_extensions(raw: &str) -> Vec<String> {
    raw.split(',')
        .map(|extension| extension.trim().trim_start_matches('.'))
        .filter(|extension| {
            !extension.is_empty() && extension.chars().all(|c| c.is_ascii_alphanumeric())
        })
        .map(str::to_string)
        .collect()
}

pub fn webview_position(x: f64, y: f64, scale_factor: f64) -> (f64, f64) {
    let divisor = if cfg!(windows) && scale_factor > 0.0 {
        scale_factor
    } else {
        1.0
    };
    (x / divisor, y / divisor)
}

pub fn forward_drag_drop(window: &tauri::WebviewWindow, event: &tauri::DragDropEvent) {
    let scale_factor = window.scale_factor().unwrap_or(1.0);
    let (kind, paths, position) = match event {
        tauri::DragDropEvent::Enter { paths, position } => {
            ("enter", dropped_paths(paths), Some(position))
        }
        tauri::DragDropEvent::Over { position } => ("over", Vec::new(), Some(position)),
        tauri::DragDropEvent::Drop { paths, position } => {
            ("drop", dropped_paths(paths), Some(position))
        }
        _ => ("leave", Vec::new(), None),
    };
    let (x, y) = position
        .map(|position| webview_position(position.x, position.y, scale_factor))
        .unwrap_or((0.0, 0.0));
    let payload = FileDropPayload { kind, paths, x, y };
    if let Err(error) = window.emit(FILE_DROP_EVENT, payload) {
        logging::error(&format!("[bridge] could not emit drag-drop event: {error}"));
    }
}

fn dropped_paths(paths: &[std::path::PathBuf]) -> Vec<DroppedPath> {
    paths
        .iter()
        .map(|path| {
            let resolved = std::fs::canonicalize(path).unwrap_or_else(|_| path.clone());
            DroppedPath {
                path: plain_path(&resolved.display().to_string()),
                directory: resolved.is_dir(),
            }
        })
        .collect()
}

fn plain_path(path: &str) -> String {
    match path.strip_prefix(r"\\?\") {
        Some(rest) => match rest.strip_prefix(r"UNC\") {
            Some(unc) => format!(r"\\{unc}"),
            None => rest.to_string(),
        },
        None => path.to_string(),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    fn args(list: &[&str]) -> impl Iterator<Item = String> {
        list.iter()
            .map(|s| s.to_string())
            .collect::<Vec<_>>()
            .into_iter()
    }

    #[test]
    fn web_and_mail_links_open_externally_and_nothing_else_does() {
        assert!(is_external_url("https://macro-deck.app/notes"));
        assert!(is_external_url("http://example.com"));
        assert!(is_external_url("mailto:support@macro-deck.app"));
        assert!(!is_external_url("file:///etc/passwd"));
        assert!(!is_external_url("javascript:alert(1)"));
        assert!(!is_external_url("data:text/html,hi"));
        assert!(!is_external_url("macrodeck://open"));
        assert!(!is_external_url("not a url"));
    }

    // Canonicalizing a dropped path resolves symlinks (issue #395), but on Windows it also returns a
    // verbatim path - and that string ends up in a Launch Application parameter, which ShellExecuteEx
    // will not take.
    #[test]
    fn a_canonicalized_path_loses_its_verbatim_prefix() {
        assert_eq!(
            plain_path(r"\\?\C:\Program Files\App\app.exe"),
            r"C:\Program Files\App\app.exe"
        );
        assert_eq!(
            plain_path(r"\\?\UNC\server\share\app.exe"),
            r"\\server\share\app.exe"
        );
        assert_eq!(
            plain_path("/Applications/Calculator.app"),
            "/Applications/Calculator.app"
        );
    }

    // WebView2 sends absent JS properties as JSON null; a strict Vec/bool field
    // makes the whole invoke fail before the picker ever opens (issue #122).
    #[test]
    fn open_dialog_options_accept_null_fields() {
        let options: OpenDialogOptions =
            serde_json::from_str(r#"{"directory":null,"extensions":null}"#).unwrap();

        assert_eq!(options.directory, None);
        assert_eq!(options.extensions, None);
    }

    #[test]
    fn open_dialog_options_accept_missing_fields() {
        let options: OpenDialogOptions = serde_json::from_str("{}").unwrap();

        assert_eq!(options.directory, None);
        assert_eq!(options.extensions, None);
    }

    #[test]
    fn open_dialog_options_read_provided_values() {
        let options: OpenDialogOptions =
            serde_json::from_str(r#"{"directory":true,"extensions":["png"]}"#).unwrap();

        assert_eq!(options.directory, Some(true));
        assert_eq!(options.extensions, Some(vec!["png".to_string()]));
    }

    #[test]
    fn drag_position_scales_only_where_the_runtime_reports_device_pixels() {
        let (x, y) = webview_position(200.0, 100.0, 2.0);

        if cfg!(windows) {
            assert_eq!((x, y), (100.0, 50.0));
        } else {
            assert_eq!((x, y), (200.0, 100.0));
        }
    }

    #[test]
    fn drag_position_survives_a_zero_scale_factor() {
        assert_eq!(webview_position(10.0, 20.0, 0.0), (10.0, 20.0));
    }

    #[test]
    fn save_file_takes_the_bytes_of_either_ipc_transport() {
        assert_eq!(
            save_file_bytes(&InvokeBody::Raw(vec![0, 255])).as_deref(),
            Some(&[0u8, 255][..])
        );
        assert_eq!(
            save_file_bytes(&InvokeBody::Json(serde_json::json!([0, 255]))).as_deref(),
            Some(&[0u8, 255][..])
        );
    }

    #[test]
    fn save_file_refuses_a_body_that_is_not_bytes() {
        for body in [
            serde_json::json!({}),
            serde_json::json!([256]),
            serde_json::json!(["a"]),
        ] {
            assert!(save_file_bytes(&InvokeBody::Json(body)).is_none());
        }
    }

    #[test]
    fn save_file_name_is_decoded_and_reduced_to_a_bare_name() {
        assert_eq!(
            sanitize_save_file_name("M%C3%BCller.macroDeckProfile"),
            "Müller.macroDeckProfile"
        );
        assert_eq!(sanitize_save_file_name("..%2F..%2Fetc%2Fpasswd"), "passwd");
        assert_eq!(
            sanitize_save_file_name("C%3A%5Ctemp%5Cpack.macroDeckIconPack"),
            "pack.macroDeckIconPack"
        );
    }

    #[test]
    fn save_file_name_falls_back_when_unusable() {
        assert_eq!(sanitize_save_file_name(""), "export");
        assert_eq!(sanitize_save_file_name("   "), "export");
        assert_eq!(sanitize_save_file_name(".."), "export");
        assert_eq!(sanitize_save_file_name("some%2Ffolder%2F"), "export");
    }

    #[test]
    fn shell_bridge_sends_the_save_file_metadata_headers() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("'save_file'"));
        assert!(script.contains(SAVE_FILE_NAME_HEADER));
        assert!(script.contains(SAVE_FILE_EXTENSIONS_HEADER));
        assert!(script.contains("encodeURIComponent"));
    }

    const SHARED_COMMANDS: [&str; 26] = [
        "get_host_port",
        "reauthenticate",
        "report_ui_connection",
        "get_shell_info",
        "get_cursor_position",
        "open_external",
        "show_open_dialog",
        // Granted everywhere although only Windows has a native picker: elsewhere it answers None.
        "pick_screen_color",
        "save_file",
        "save_backup",
        "take_opened_files",
        "take_deep_links",
        // Only the macOS menu ever parks an action, but the grant is shared:
        // the UI drains the slot on every platform rather than branching on one.
        "take_menu_action",
        "set_hotkey_capture",
        "check_for_update",
        "get_update_state",
        "request_update_check",
        "cancel_update_download",
        "get_update_channel",
        "set_update_channel",
        // Granted everywhere although Automatic is meaningless on Linux
        // (issue #715): the preference is still safe to read and set there,
        // and get_update_mode reports automaticSupported so the UI can hide
        // the option without knowing the platform itself.
        "get_update_mode",
        "set_update_mode",
        // Granted everywhere although the setting is macOS-only: the get is
        // what the UI asks to find out whether to render it at all (issue #378).
        "get_hide_dock_icon",
        "set_hide_dock_icon",
        "get_start_minimized",
        "set_start_minimized",
    ];

    const IN_APP_UPDATE_COMMANDS: [&str; 1] = ["install_update"];

    #[test]
    fn every_app_command_is_wired_up_end_to_end() {
        let handler = include_str!("main.rs");
        let manifest = include_str!("../build.rs");
        let dev_capability = include_str!("../capabilities/main.json");
        let runtime_capability = include_str!("window.rs");
        let script = include_str!("shell-bridge.js");

        for command in SHARED_COMMANDS {
            let permission = format!("allow-{}", command.replace('_', "-"));
            assert!(
                handler.contains(command),
                "{command} is missing from the invoke handler in main.rs"
            );
            assert!(
                manifest.contains(command),
                "{command} is missing from the app manifest in build.rs"
            );
            assert!(
                dev_capability.contains(&permission),
                "{permission} is missing from capabilities/main.json"
            );
            assert!(
                runtime_capability.contains(&permission),
                "{permission} is missing from the runtime capability in window.rs"
            );
            assert!(
                script.contains(&format!("'{command}'")),
                "{command} is never invoked from shell-bridge.js, so the UI cannot reach it"
            );
        }

        let in_app_update_capability = include_str!("../capabilities/in-app-update.json");
        for command in IN_APP_UPDATE_COMMANDS {
            let permission = format!("allow-{}", command.replace('_', "-"));
            assert!(
                handler.contains(command),
                "{command} is missing from the invoke handler in main.rs"
            );
            assert!(
                manifest.contains(command),
                "{command} is missing from the app manifest in build.rs"
            );
            assert!(
                in_app_update_capability.contains(&permission),
                "{permission} is missing from capabilities/in-app-update.json"
            );
            assert!(
                runtime_capability.contains(&permission),
                "{permission} is missing from the runtime capability in window.rs"
            );
        }
    }

    #[test]
    fn shell_version_resolves_through_the_baked_release_version() {
        let source = include_str!("bridge.rs");
        assert!(source.contains("shell_version: updater::current_version(&app)"));
    }

    #[test]
    fn in_app_install_is_not_granted_on_linux() {
        let dev_capability = include_str!("../capabilities/main.json");
        assert!(
            !dev_capability.contains("allow-install-update"),
            "capabilities/main.json must not grant allow-install-update"
        );

        let in_app_update_capability = include_str!("../capabilities/in-app-update.json");
        let parsed: serde_json::Value = serde_json::from_str(in_app_update_capability)
            .expect("capabilities/in-app-update.json must be valid JSON");
        let platforms: Vec<&str> = parsed["platforms"]
            .as_array()
            .expect("in-app-update.json must declare a platforms array")
            .iter()
            .map(|value| value.as_str().expect("platforms entries must be strings"))
            .collect();
        assert!(platforms.contains(&"windows"));
        assert!(platforms.contains(&"macOS"));
        assert!(!platforms.contains(&"linux"));

        let runtime_capability = include_str!("window.rs");
        let in_app_update_block = runtime_capability
            .split("main-window-runtime-in-app-update")
            .nth(1)
            .and_then(|rest| rest.split("app.add_capability(in_app_update)").next())
            .expect("window.rs must define the main-window-runtime-in-app-update capability");
        assert!(in_app_update_block.contains("Target::Windows"));
        assert!(in_app_update_block.contains("Target::MacOS"));
        assert!(!in_app_update_block.contains("Target::Linux"));
    }

    #[test]
    fn shell_bridge_exposes_the_cursor_position_command() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("getCursorPosition"));
        assert!(script.contains("'get_cursor_position'"));
    }

    #[test]
    fn shell_bridge_exposes_the_update_channel_commands() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("getUpdateChannel"));
        assert!(script.contains("'get_update_channel'"));
        assert!(script.contains("setUpdateChannel"));
        assert!(script.contains("'set_update_channel'"));
    }

    #[test]
    fn shell_bridge_exposes_the_update_mode_commands() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("getUpdateMode"));
        assert!(script.contains("'get_update_mode'"));
        assert!(script.contains("setUpdateMode"));
        assert!(script.contains("'set_update_mode'"));
    }

    #[test]
    fn shell_bridge_exposes_the_dock_icon_commands() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("getHideDockIcon"));
        assert!(script.contains("'get_hide_dock_icon'"));
        assert!(script.contains("setHideDockIcon"));
        assert!(script.contains("'set_hide_dock_icon'"));
    }

    #[test]
    fn shell_bridge_exposes_the_host_stopping_event() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("onHostStopping"));
        assert!(script.contains(&format!("'{}'", crate::HOST_STOPPING_EVENT)));
    }

    #[test]
    fn save_file_extensions_keep_only_plain_extensions() {
        assert_eq!(
            parse_save_file_extensions(".macroDeckProfile, zip"),
            vec!["macroDeckProfile".to_string(), "zip".to_string()]
        );
        assert!(parse_save_file_extensions("").is_empty());
        assert!(parse_save_file_extensions("../*, a b").is_empty());
    }

    fn fresh_manual_launch() -> LaunchContext {
        LaunchContext {
            packaged: true,
            ..LaunchContext::default()
        }
    }

    #[test]
    fn a_fresh_launch_follows_the_stored_preference() {
        assert!(starts_hidden(LaunchContext {
            stored: Some(true),
            ..fresh_manual_launch()
        }));
        assert!(!starts_hidden(LaunchContext {
            stored: Some(false),
            ..fresh_manual_launch()
        }));
        assert!(!starts_hidden(LaunchContext {
            stored: Some(false),
            launch_flags: true,
            ..fresh_manual_launch()
        }));
    }

    #[test]
    fn an_unset_preference_keeps_the_autostart_flag_rule() {
        assert!(starts_hidden(LaunchContext {
            launch_flags: true,
            ..fresh_manual_launch()
        }));
        assert!(!starts_hidden(fresh_manual_launch()));
    }

    #[test]
    fn a_launch_that_asks_for_something_always_shows_the_window() {
        for launch in [
            LaunchContext {
                link: true,
                ..fresh_manual_launch()
            },
            LaunchContext {
                pending_work: true,
                ..fresh_manual_launch()
            },
            LaunchContext {
                window_requested: true,
                ..fresh_manual_launch()
            },
        ] {
            assert!(!starts_hidden(LaunchContext {
                stored: Some(true),
                launch_flags: true,
                ..launch
            }));
        }
    }

    #[test]
    fn a_relaunch_restores_the_session_it_replaces() {
        assert!(!starts_hidden(LaunchContext {
            relaunched: true,
            stored: Some(true),
            ..fresh_manual_launch()
        }));
        assert!(starts_hidden(LaunchContext {
            relaunched: true,
            stored: Some(true),
            launch_flags: true,
            ..fresh_manual_launch()
        }));
    }

    #[test]
    fn a_development_build_never_starts_hidden() {
        assert!(!starts_hidden(LaunchContext {
            packaged: false,
            stored: Some(true),
            launch_flags: true,
            ..LaunchContext::default()
        }));
    }

    #[test]
    fn shell_bridge_exposes_the_start_minimized_commands() {
        let script = include_str!("shell-bridge.js");

        assert!(script.contains("getStartMinimized"));
        assert!(script.contains("setStartMinimized"));
    }

    #[test]
    fn hidden_start_requires_both_launch_flags() {
        assert!(has_launch_flags(args(&[
            "app",
            "--autostart",
            "--minimized"
        ])));
        assert!(!has_launch_flags(args(&["app", "--autostart"])));
        assert!(!has_launch_flags(args(&["app", "--minimized"])));
        assert!(!has_launch_flags(args(&["app"])));
    }
}
