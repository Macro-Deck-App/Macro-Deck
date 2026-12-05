use std::fs;
use std::path::{Path, PathBuf};

use serde::Serialize;
use tauri::AppHandle;

use crate::dock_icon::parse_stored;

const STORE_FILE_NAME: &str = "start-minimized";

#[derive(Serialize, Debug, PartialEq, Eq)]
#[serde(rename_all = "camelCase")]
pub struct StartMinimizedStatus {
    pub enabled: bool,
    pub stored: bool,
}

impl StartMinimizedStatus {
    fn from_stored(stored: Option<bool>) -> Self {
        Self {
            enabled: stored.unwrap_or(false),
            stored: stored.is_some(),
        }
    }
}

fn store_path(dir: &Path) -> PathBuf {
    dir.join(STORE_FILE_NAME)
}

pub(crate) fn read_stored(dir: &Path) -> Option<bool> {
    fs::read_to_string(store_path(dir))
        .ok()
        .and_then(|raw| parse_stored(&raw))
}

pub(crate) fn write_stored(dir: &Path, enabled: bool) -> std::io::Result<()> {
    fs::create_dir_all(dir)?;
    fs::write(store_path(dir), if enabled { "true" } else { "false" })
}

fn config_dir(app: &AppHandle) -> PathBuf {
    crate::portable::app_config_dir(app).unwrap_or_else(|_| Path::new(".").to_path_buf())
}

pub fn stored(app: &AppHandle) -> Option<bool> {
    read_stored(&config_dir(app))
}

pub fn store(app: &AppHandle, enabled: bool) -> std::io::Result<()> {
    write_stored(&config_dir(app), enabled)
}

pub(crate) fn adopted_from_launch_flags(stored: Option<bool>, launch_flags: bool) -> bool {
    stored.is_none() && launch_flags
}

#[tauri::command]
pub fn get_start_minimized(app: AppHandle) -> StartMinimizedStatus {
    StartMinimizedStatus::from_stored(stored(&app))
}

#[tauri::command]
pub fn set_start_minimized(app: AppHandle, enabled: bool) -> Result<StartMinimizedStatus, String> {
    store(&app, enabled).map_err(|error| error.to_string())?;
    Ok(StartMinimizedStatus::from_stored(Some(enabled)))
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn the_status_tells_an_unset_preference_from_a_stored_false() {
        assert_eq!(
            StartMinimizedStatus::from_stored(None),
            StartMinimizedStatus {
                enabled: false,
                stored: false
            }
        );
        assert_eq!(
            StartMinimizedStatus::from_stored(Some(false)),
            StartMinimizedStatus {
                enabled: false,
                stored: true
            }
        );
        assert_eq!(
            StartMinimizedStatus::from_stored(Some(true)),
            StartMinimizedStatus {
                enabled: true,
                stored: true
            }
        );
    }

    #[test]
    fn an_unset_preference_adopts_the_autostart_minimized_flags() {
        assert!(adopted_from_launch_flags(None, true));
        assert!(!adopted_from_launch_flags(None, false));
        assert!(!adopted_from_launch_flags(Some(false), true));
        assert!(!adopted_from_launch_flags(Some(true), true));
    }

    #[test]
    fn the_status_serializes_as_camel_case() {
        let value = serde_json::to_value(StartMinimizedStatus::from_stored(Some(true))).unwrap();
        assert_eq!(value["enabled"], true);
        assert_eq!(value["stored"], true);
    }

    #[test]
    fn a_written_preference_round_trips_through_disk() {
        let dir = std::env::temp_dir().join(format!(
            "macro-deck-start-minimized-{}-{}",
            std::process::id(),
            line!()
        ));
        assert_eq!(read_stored(&dir), None);

        write_stored(&dir, true).expect("write must succeed");
        assert_eq!(read_stored(&dir), Some(true));

        write_stored(&dir, false).expect("overwrite must succeed");
        assert_eq!(read_stored(&dir), Some(false));

        let _ = fs::remove_dir_all(&dir);
    }
}
