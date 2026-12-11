---
title: File System
description: How Macro Deck creates, reads, writes, copies, moves and deletes files and folders on the computer it runs on, runs automations when files in a folder change, and measures the size of folders you choose.
---

The File System integration works with files and folders on the computer Macro Deck runs on. Its actions
create, read, write, copy, move, rename and delete files and folders, check whether they exist and save details
about them in variables. Its triggers run automations when files in a folder are created, changed, deleted or
renamed. Its variables show the last action and event, and the size of folders you monitor. It works on Windows,
macOS and Linux and needs no account or online service.

## Turning it on

Open **Integrations**, choose **File System** and turn it on. It is off by default, because its actions can
change and delete files. It needs no setup.

## Examples

### Write a note to a file with one press

1. Add an **Action Button** with the action **Write to File**.
2. Enter the **File**, for example `~/Documents/stream-notes.txt`.
3. Leave **Mode** on **Append** and **Add a line break** on, and enter the **Text**, for example
   `Highlight at {{ vars.obs_local_streaming_timecode }}` to note the stream time from
   [OBS Studio](/guide/obs-studio/).

Every press adds one line. A missing file is created.

### Move your newest recording to another folder

1. Add **Find Newest or Oldest File** with the **Folder** of your recordings, **Find** set to **Newest file**,
   the **Name filter** `*.mp4;*.mkv` and `newest_recording` as **Save to variable**.
2. Add **Move File** below it with `{{ vars.newest_recording }}` as **Source file**.
3. Enter the folder to move it to as **Destination**, for example a folder on your NAS.

### Get told when a new screenshot arrives

1. Create an [automation](/guide/automations/) with the event **File Created**.
2. Pick your screenshot **Folder** and enter `*.png` as **Name filter**.
3. Add **Show Macro Deck notification** with the **Title** `New screenshot` and the **Message**
   `{{ event.name }}`.

### Show how full your Downloads folder is

1. On the **Monitored folders** tab, choose **Add folder**, name it `Downloads` and enter its path. See
   [Monitored folders](#monitored-folders).
2. Use the label `{{ vars.file_system_folder_downloads_size_gb | round: 1 }} GB`.

## Paths

Every path is a full path on the computer running Macro Deck, for example `C:\Users\me\Videos\clip.mp4` or
`/home/me/Videos/clip.mp4`. A path that starts with `~` starts in your home folder, so `~/Videos` works on every
platform. Paths, names and text can contain variables and templates, which Macro Deck fills in before the action
runs.

Actions that change something (create, write, copy, move, rename and delete) stop with an error and change nothing
when the finished path ends in `/` or `\`, or contains an empty folder name (`//`) or `..`. This usually means a
variable in the path was empty, and it keeps such a path from pointing somewhere you did not intend. A drive on its
own, such as `E:\` or `/`, is fine as a destination. Actions that only read (Read File, File Exists, Get File Info,
List Folder, Find Newest or Oldest File) accept these paths.

## File actions

| Action | What it does |
| --- | --- |
| **Create File** | Creates a file, optionally with **Text** in it. The folder it goes in must exist. |
| **Read File** | Reads a text file of up to 1 MB into the Text variable you choose under **Save to variable**. |
| **Write to File** | With the **Mode** **Append** (the default), adds the **Text** to the end of the file, on a new line when **Add a line break** is on. With **Replace**, overwrites the whole file with the text. A missing file is created. |
| **Copy File** | Copies a file to the **Destination**. |
| **Move File** | Moves a file to the **Destination**, also to another drive. |
| **Rename File** | Gives a file a **New name** in the same folder. Enter only the name, without a folder. |
| **Delete File** | Moves a file to the trash or deletes it permanently. |
| **File Exists** | Writes `true` or `false` into a Boolean variable. |
| **Get File Info** | Saves one **Detail** about a file in a variable: its size in bytes, when it was last changed or created, its name, its name without the extension, its extension, its folder or its full path. Dates use the format `2026-03-14T09:30:00` in local time. Use a Number variable for the size. |

Text is written as UTF-8 and read as UTF-8 unless the file starts with a byte order mark for another Unicode
encoding.

**Replace** in **Write to File** and **Replace it** in **Create File** first write the new text to a temporary file
next to the old one and then swap it in, so a failed write leaves the old content as it was. The new file keeps the
old file's permissions, but it belongs to the user Macro Deck runs as, macOS tags and other extended attributes are
not kept, and hard links to the old file keep the old content.

## Folder actions

| Action | What it does |
| --- | --- |
| **Create Folder** | Creates a folder and any missing folders above it. It does nothing if the folder already exists. |
| **Rename Folder** | Gives a folder a **New name** in the same place. |
| **Move Folder** | Moves a folder and everything in it to the **Destination**, also to another drive. |
| **Copy Folder** | Copies a folder and everything in it, hidden files included, to the **Destination**. Links to other folders inside it are left out. If a folder with the same name is already there, it stops unless **Merge into the existing folder** is on. |
| **Delete Folder** | Moves a folder to the trash or deletes it permanently. |
| **Folder Exists** | Writes `true` or `false` into a Boolean variable. |
| **List Folder** | Saves the **Files**, **Folders** or **Files and folders** in a folder in a Text variable, one per line, sorted by name. **Show as** chooses between **Full paths** and **Names only**. **Save count to variable** optionally saves how many entries were found in a Number variable. |
| **Find Newest or Oldest File** | Saves the full path of the most recently or least recently changed file in a folder in a Text variable. It fails when no file matches. |

**List Folder** and **Find Newest or Oldest File** take a **Name filter** and **Include subfolders**. The filter
uses `*` for any text and `?` for one character, and several patterns are separated with `;`, for example
`*.mp4;*.mkv`. `*` matches everything.

### Destinations

When the **Destination** of a copy or move is an existing folder, the file or folder goes into it and keeps its
name. Otherwise the destination is the new full path, so a move can rename at the same time.

**If it already exists** decides what happens when a file with the same name is already there: **Stop with an
error** (the default), **Replace it** or **Keep the existing one**. **Move Folder** never merges two folders: if a
folder with the same name is already at the destination, it stops and changes nothing. **Copy Folder** does the
same unless **Merge into the existing folder** is on; then **If it already exists** decides for each file in the
copy.

Nothing is ever written through a link (a symbolic link or, on Windows, a junction). **Copy File**, **Move File**,
**Copy Folder** and **Create File** with **Replace it**, and **Write to File** with **Replace**, stop and change
nothing when the file to be replaced is a link. A merge stops when the existing folder, or any file or folder in it
that the copy would touch, is a link.

## Deleting

**Delete File** and **Delete Folder** move the item to the trash by default. Choose **Delete permanently** under
**Delete** to remove it for good; permanently deleted items cannot be restored.

If an item cannot be moved to the trash, for example on a network drive or on Linux without the `gio` tool, the
action stops with an error and deletes nothing. Choose **Delete permanently** in that case.

A folder that is not empty is only deleted with **Include contents** turned on.

Deleting a folder that is a link removes only the link. The folder it points to and everything in it stay as they
are.

## Safeguards

- Drives, mounted volumes, your home folder and the folders that contain it are never deleted, moved, renamed or
  copied as a whole, also not under another spelling such as a link to them.
- A folder that has another drive mounted somewhere inside it, such as a NAS share or a USB stick under `/media`,
  cannot be deleted permanently or moved to another drive. Moving it to the trash still works.
- A folder is never copied or moved into itself, also not through a link that points into it.
- **Move Folder** to another drive copies the folder and then deletes only what it copied, so files that appear in the
  folder during the move stay where they are and the action reports it. A folder that contains a link cannot be
  moved to another drive.
- Copying a folder, moving it to another drive or deleting it permanently stops before it changes anything when
  the folder holds more than 10,000 files and folders.
- **List Folder** and **Find Newest or Oldest File** search through at most 100,000 files and folders with
  **Include subfolders** turned on. A single folder is always read in full.
- Nothing is overwritten unless **If it already exists** is set to **Replace it**.
- A file that another program is writing to can still be read. A file locked by another program makes the
  action fail with a message saying so.

## Triggers

The File System integration offers five events for automations and widget flows:

| Event | When |
| --- | --- |
| **File Created** | A file or folder was created in the folder. The event carries its **Path**, **Name** and whether it **Is a folder** |
| **File Changed** | A file in the folder was changed. The event carries its **Path** and **Name** |
| **File Deleted** | A file or folder was deleted from the folder. The event carries its **Path** and **Name** |
| **File Renamed** | A file or folder in the folder was renamed. The event carries the new **Path** and **Name**, the **Previous path** and **Previous name**, and whether it **Is a folder** |
| **Folder Contents Changed** | Anything in the folder was created, changed, deleted or renamed. The event carries the **Number of changes** |

Every trigger watches the **Folder** you choose. **Name filter** limits it to matching names, `*` (the default)
reacts to every file, and **Include subfolders** watches every subfolder as well.

Changes that come in quick bursts arrive as one event: a file that is still being written raises one **File
Created** once writing has stopped for half a second, and a file saved several times in a row raises one **File
Changed**. A burst is reported at the latest two seconds after it started. When so many changes happen at once
that the computer drops some, **Folder Contents Changed** fires with a **Number of changes** of `0`.

Changes made by the integration's own actions never fire these events, so an automation that writes into the
folder it watches cannot set off a loop.

If the watched folder does not exist, the integration shows the issue **A watched folder does not exist**, and the
triggers start working within a few seconds of the folder being created. If a folder cannot be watched, it shows **A folder cannot be
watched**, and Macro Deck tries again automatically.

## Variables

The integration provides these variables:

| Variable | Shows |
| --- | --- |
| `file_system_last_action` | The id of the File System action that ran last, for example `copy-file`. |
| `file_system_last_path` | The path that action worked on: its **File**, **Folder** or **Source**. |
| `file_system_last_result` | `succeeded`, `failed` or `cancelled`. |
| `file_system_last_error` | The error message of the last action, or empty when it succeeded. |
| `file_system_last_event` | The kind of the last change a trigger reacted to: `created`, `modified`, `deleted`, `renamed` or `folder_changed`. |
| `file_system_last_event_path`, `file_system_last_event_name` | The full path and the name of the file or folder that changed. |
| `file_system_last_event_old_path` | The previous path of a renamed file or folder, otherwise empty. |
| `file_system_last_event_time` | When the change was reported, for example `2026-03-14T09:30:00+01:00`. |
| `file_system_folder_<name>_size_gb` | The size of a [monitored folder](#monitored-folders) in GB. |
| `file_system_folder_<name>_files` | The number of files in a monitored folder. |

The last event only changes for a change that at least one of your triggers asked for, and the integration's own
actions never change it. These variables update a moment after the action or change, so the next step of the same
flow may still see the previous value, and when two automations run at the same time one may already have replaced
the other's values. Within one flow, rely on what the step itself gives you:
the variable an action saves its result to under **Save to variable**, and the values a trigger's event carries.

The File System integration has no variables for drives. The System integration already shows every disk as
`system_disk_0_*`, `system_disk_1_*` and so on, with `_total_bytes`, `_used_bytes`, `_free_bytes` and
`_usage_percent` (see [System variables](/guide/variables/)). To show the free space in GB, divide in a
template, for example `{{ vars.system_disk_0_free_bytes | divided_by: 1000000000.0 | round: 1 }} GB free`.

## Monitored folders

The integration's **Monitored folders** tab measures the size of folders you choose. Open **Integrations**, choose
**File System**, open **Monitored folders** and choose **Add folder**. Enter a **Name**, the full path of the
**Folder** and how often to measure it under **Measure every (minutes)**: 5 minutes by default, at least 1 minute
and at most 1,440 minutes (one day). You can monitor up to 50 folders. Choose a folder to change it, or remove it
with the trash button.

Each folder gets two variables named after it: a folder named **Downloads** gives
`file_system_folder_downloads_size_gb` and `file_system_folder_downloads_files`. The variable names stay the same
when you rename the folder later. A name without Latin letters gets a name like `file_system_folder_folder_1a2b3c4d`
instead. Removing a folder from the tab deletes its two variables; the folder on disk is not touched.

The size is the sum of all files in the folder and its subfolders, hidden files included, with 1 GB being
1,000,000,000 bytes as macOS shows it (Windows Explorer divides by 1,073,741,824, so it shows a smaller number).
Links are not followed, so a link to another folder does not count that folder's files. Files that Macro Deck may not
read are left out.

Measuring only reads: it never creates, changes, moves or deletes anything in the folder. It does read the details
of every file and folder in it, so measuring a large folder every minute keeps the disk busy. Choose a longer interval
for large folders. A folder is measured right after you add it and when Macro Deck starts.

Until a folder has been measured, and while it cannot be measured, its variables are unavailable rather than `0`.
The integration then shows one of these issues:

- **A monitored folder does not exist**: the folder is missing. Its variables come back with the next measurement
  after it exists again.
- **A monitored folder cannot be read**: Macro Deck has no access to the folder itself.
- **A monitored folder is too large to measure**: the folder holds more than 100,000 files and folders. Monitor a
  smaller subfolder instead.
- **A monitored folder could not be measured**: another error occurred. Macro Deck tries again at the next
  interval.

## Platforms

- **Linux** does not always record when a file was created. **Get File Info** then reports the time its details
  last changed instead. Moving to the trash needs the `gio` tool, which comes with most desktops. Watching many
  subfolders can exceed the system's limit of watched folders; raise `fs.inotify.max_user_watches` if a trigger
  with **Include subfolders** reports **A folder cannot be watched**.
- **macOS** asks whether Macro Deck may access protected folders such as **Desktop**, **Documents** and
  **Downloads** the first time an action or trigger uses one. Until you allow it in **System Settings > Privacy &
  Security > Files and Folders**, actions there fail with a missing-permission error, and a monitored folder there
  shows **A monitored folder cannot be read**.
- **macOS** can report a file that existed for only a moment, such as a temporary file an app creates and
  removes right away, as deleted.
- **Windows** reports a file that another program holds open as in use.
