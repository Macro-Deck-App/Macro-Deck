use std::path::PathBuf;
use std::sync::atomic::{AtomicBool, Ordering};
use std::sync::Arc;

use serde::Deserialize;
use serde_json::{json, Value};
use tauri::WebviewWindow;
use webview2_com::Microsoft::Web::WebView2::Win32::ICoreWebView2;
use webview2_com::{
    CallDevToolsProtocolMethodCompletedHandler, CoTaskMemPWSTR,
    DevToolsProtocolEventReceivedEventHandler,
};
use windows::Win32::UI::Shell::{
    FILEOPENDIALOGOPTIONS, FOS_ALLOWMULTISELECT, FOS_FILEMUSTEXIST, FOS_FORCEFILESYSTEM,
    FOS_PICKFOLDERS,
};

use crate::localization::{self, keys};
use crate::logging;
use crate::windows_file_dialog::{self, DialogFilter};

const CHOOSER_OPENED_EVENT: &str = "Page.fileChooserOpened";

#[derive(Deserialize)]
#[serde(rename_all = "camelCase")]
struct ChooserOpened {
    mode: String,
    backend_node_id: Option<i64>,
}

#[derive(Clone, Copy, Debug, PartialEq)]
enum Selection {
    File,
    Files,
    Folder,
}

struct OpenChooser(Arc<AtomicBool>);

impl OpenChooser {
    fn begin(is_open: &Arc<AtomicBool>) -> Option<Self> {
        (!is_open.swap(true, Ordering::SeqCst)).then(|| Self(is_open.clone()))
    }
}

impl Drop for OpenChooser {
    fn drop(&mut self) {
        self.0.store(false, Ordering::SeqCst);
    }
}

// WebView2 cancels every file input at once while the app runs as administrator, so the shell
// answers the page's file chooser with its own Open dialog.
pub fn install(window: &WebviewWindow) {
    let target = window.clone();
    let result =
        window.with_webview(
            move |webview| match unsafe { webview.controller().CoreWebView2() } {
                Ok(core) => intercept_choosers(&core, target),
                Err(error) => logging::error(&format!("[file-chooser] no WebView2 core: {error}")),
            },
        );
    if let Err(error) = result {
        logging::error(&format!(
            "[file-chooser] could not reach the WebView: {error}"
        ));
    }
}

fn intercept_choosers(core: &ICoreWebView2, window: WebviewWindow) {
    let is_open = Arc::new(AtomicBool::new(false));
    let handler =
        DevToolsProtocolEventReceivedEventHandler::create(Box::new(move |core, arguments| {
            let (Some(core), Some(arguments)) = (core, arguments) else {
                return Ok(());
            };
            let mut payload = Default::default();
            unsafe { arguments.ParameterObjectAsJson(&mut payload)? };
            let payload = CoTaskMemPWSTR::from(payload).to_string();
            if let Some(chooser) = OpenChooser::begin(&is_open) {
                on_chooser_opened(&core, &window, chooser, &payload);
            }
            Ok(())
        }));

    let event = CoTaskMemPWSTR::from(CHOOSER_OPENED_EVENT);
    let mut token = 0;
    let subscribed = unsafe {
        core.GetDevToolsProtocolEventReceiver(*event.as_ref().as_pcwstr())
            .and_then(|receiver| receiver.add_DevToolsProtocolEventReceived(&handler, &mut token))
    };
    if let Err(error) = subscribed {
        logging::error(&format!("[file-chooser] could not subscribe: {error}"));
        return;
    }

    // An intercepted chooser whose event never arrives is a dead button, so interception starts
    // only once events are known to be delivered.
    let target = core.clone();
    call_devtools(core, "Page.enable", json!({}), move |enabled| {
        if enabled.is_some() {
            call_devtools(
                &target,
                "Page.setInterceptFileChooserDialog",
                json!({ "enabled": true }),
                |_| {},
            );
        }
    });
}

fn on_chooser_opened(
    core: &ICoreWebView2,
    window: &WebviewWindow,
    chooser: OpenChooser,
    payload: &str,
) {
    let opened = match serde_json::from_str::<ChooserOpened>(payload) {
        Ok(opened) => opened,
        Err(error) => {
            logging::error(&format!("[file-chooser] unexpected event: {error}"));
            return;
        }
    };
    let Some(input) = opened.backend_node_id else {
        logging::error("[file-chooser] the chooser belongs to no input");
        return;
    };

    let window = window.clone();
    call_devtools(
        core,
        "DOM.describeNode",
        json!({ "backendNodeId": input }),
        move |description| {
            let description = description.unwrap_or_default();
            let selection = selection(&opened.mode, &description);
            let filters = dialog_filters(
                accepted_extensions(&description),
                localization::t(keys::FILES_OPEN_DIALOG_FILTER),
                localization::t(keys::FILES_ALL_FILES_FILTER),
            );
            pick_and_deliver(window, chooser, input, selection, filters);
        },
    );
}

fn pick_and_deliver(
    window: WebviewWindow,
    chooser: OpenChooser,
    input: i64,
    selection: Selection,
    filters: Vec<DialogFilter>,
) {
    let parent = window.hwnd().ok().map(|handle| handle.0 as isize);
    std::thread::spawn(move || {
        let picked = windows_file_dialog::pick(parent, filters, dialog_options(selection));
        if picked.is_empty() {
            return;
        }
        let result = window.with_webview(move |webview| {
            let _chooser = chooser;
            match unsafe { webview.controller().CoreWebView2() } {
                Ok(core) => deliver(&core, input, &picked),
                Err(error) => logging::error(&format!("[file-chooser] no WebView2 core: {error}")),
            }
        });
        if let Err(error) = result {
            logging::error(&format!(
                "[file-chooser] could not deliver the files: {error}"
            ));
        }
    });
}

fn deliver(core: &ICoreWebView2, input: i64, picked: &[PathBuf]) {
    let files: Vec<String> = picked
        .iter()
        .map(|path| path.display().to_string())
        .collect();
    call_devtools(
        core,
        "DOM.setFileInputFiles",
        json!({ "files": files, "backendNodeId": input }),
        |_| {},
    );
}

fn call_devtools(
    core: &ICoreWebView2,
    method: &'static str,
    parameters: Value,
    on_completed: impl FnOnce(Option<Value>) + 'static,
) {
    let handler =
        CallDevToolsProtocolMethodCompletedHandler::create(Box::new(move |result, response| {
            if let Err(error) = &result {
                logging::error(&format!(
                    "[file-chooser] {method} failed: {error} {response}"
                ));
            }
            on_completed(
                result
                    .ok()
                    .map(|()| serde_json::from_str(&response).unwrap_or_default()),
            );
            Ok(())
        }));
    let name = CoTaskMemPWSTR::from(method);
    let parameters = CoTaskMemPWSTR::from(parameters.to_string().as_str());
    let started = unsafe {
        core.CallDevToolsProtocolMethod(
            *name.as_ref().as_pcwstr(),
            *parameters.as_ref().as_pcwstr(),
            &handler,
        )
    };
    if let Err(error) = started {
        logging::error(&format!("[file-chooser] could not call {method}: {error}"));
    }
}

fn attribute<'a>(description: &'a Value, name: &str) -> Option<&'a str> {
    description["node"]["attributes"]
        .as_array()?
        .as_chunks::<2>()
        .0
        .iter()
        .find(|pair| pair[0] == name)?[1]
        .as_str()
}

fn selection(mode: &str, description: &Value) -> Selection {
    if attribute(description, "webkitdirectory").is_some() {
        Selection::Folder
    } else if mode == "selectMultiple" {
        Selection::Files
    } else {
        Selection::File
    }
}

fn dialog_options(selection: Selection) -> FILEOPENDIALOGOPTIONS {
    match selection {
        Selection::File => FOS_FILEMUSTEXIST | FOS_FORCEFILESYSTEM,
        Selection::Files => FOS_FILEMUSTEXIST | FOS_FORCEFILESYSTEM | FOS_ALLOWMULTISELECT,
        Selection::Folder => FOS_PICKFOLDERS | FOS_FORCEFILESYSTEM,
    }
}

// An entry without a leading dot is a MIME type, which the Open dialog cannot filter by.
fn accepted_extensions(description: &Value) -> Vec<String> {
    attribute(description, "accept")
        .unwrap_or_default()
        .split(',')
        .map(str::trim)
        .filter(|entry| !entry.is_empty())
        .map(|entry| entry.strip_prefix('.').map(str::to_string))
        .collect::<Option<Vec<_>>>()
        .unwrap_or_default()
}

fn dialog_filters(
    extensions: Vec<String>,
    accepted_label: String,
    all_files_label: String,
) -> Vec<DialogFilter> {
    DialogFilter::for_extensions(accepted_label, &extensions)
        .into_iter()
        .chain([DialogFilter::all_files(all_files_label)])
        .collect()
}

#[cfg(test)]
mod tests {
    use super::*;

    fn input(attributes: &[&str]) -> Value {
        json!({ "node": { "attributes": attributes } })
    }

    #[test]
    fn a_plain_input_takes_one_file() {
        let input = input(&["type", "file"]);
        assert_eq!(selection("selectSingle", &input), Selection::File);
        assert!(!dialog_options(Selection::File).contains(FOS_ALLOWMULTISELECT));
    }

    #[test]
    fn a_multiple_input_takes_several_files() {
        let input = input(&["type", "file", "multiple", ""]);
        assert_eq!(selection("selectMultiple", &input), Selection::Files);
        assert!(dialog_options(Selection::Files).contains(FOS_ALLOWMULTISELECT));
    }

    #[test]
    fn a_directory_input_takes_a_folder() {
        let input = input(&["type", "file", "webkitdirectory", ""]);
        assert_eq!(selection("selectMultiple", &input), Selection::Folder);
        assert!(dialog_options(Selection::Folder).contains(FOS_PICKFOLDERS));
    }

    #[test]
    fn only_items_with_a_path_can_be_picked() {
        for selection in [Selection::File, Selection::Files, Selection::Folder] {
            assert!(dialog_options(selection).contains(FOS_FORCEFILESYSTEM));
        }
    }

    #[test]
    fn accepted_types_come_before_all_files() {
        let input = input(&["type", "file", "accept", ".png, .jpg"]);
        let filters = dialog_filters(accepted_extensions(&input), "Files".into(), "All".into());
        assert_eq!(
            filters,
            [
                DialogFilter::for_extensions("Files".into(), &["png".into(), "jpg".into()])
                    .unwrap(),
                DialogFilter::all_files("All".into())
            ]
        );
    }

    #[test]
    fn an_input_without_usable_extensions_offers_all_files_only() {
        for input in [
            Value::Null,
            input(&["type", "file"]),
            input(&["accept", "image/*,.png"]),
        ] {
            let filters = dialog_filters(accepted_extensions(&input), "Files".into(), "All".into());
            assert_eq!(filters, [DialogFilter::all_files("All".into())]);
        }
    }

    #[test]
    fn an_input_that_could_not_be_described_still_gets_a_dialog() {
        assert_eq!(selection("selectSingle", &Value::Null), Selection::File);
        assert_eq!(selection("selectMultiple", &Value::Null), Selection::Files);
    }

    #[test]
    fn a_second_chooser_is_refused_until_the_first_one_ends() {
        let is_open = Arc::new(AtomicBool::new(false));
        let first = OpenChooser::begin(&is_open);
        assert!(first.is_some());
        assert!(OpenChooser::begin(&is_open).is_none());
        drop(first);
        assert!(OpenChooser::begin(&is_open).is_some());
    }
}
