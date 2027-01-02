---
title: Backups
description: Create backups, keep the recovery key safe, and restore a backup, also one from another computer.
---

**Settings > Backups** keeps full backups of your profiles, scripts, automations, variables, icons,
imported fonts, plugins, integrations, app settings and account. Every backup is encrypted.

Every backup holds everything, but Macro Deck stores content that did not change only once. A second
backup therefore takes about as much disk space as what changed since the last one, not the size of all
your data again. It still reads all your data to find out what changed, so it is faster than the first
backup, but not instant.

## Create a backup

Choose **Create backup**. Under **Schedule** you can also let Macro Deck make backups on a schedule and
before Macro Deck or plugin updates. **Keep latest** sets how many backups stay before older ones are
deleted.

While a backup is made, Macro Deck shows which step it is on and how far it is, and once it can estimate it,
about how long is left. Until then the bar only shows that it is working. Backups that Macro Deck makes on its
own show the same progress: before a Macro Deck update, before a plugin update and before a restore.

A running backup also appears in the notification center with its progress and a **Cancel** button, so you
can follow it after closing its dialog; a finished backup stays there as **Backup completed**, a failed one as
an error. **Cancel backup** stops a backup while it runs and keeps nothing of it. When the backup was made before an
update, a plugin update or a restore, cancelling it cancels that too, so nothing changes without its backup.

If Macro Deck cannot read a file while it makes a backup, for example because another program has it open,
the backup is still saved without that file and the notification center shows **Backup is incomplete**.
Close the program that uses the file and create the backup again.

## Size and disk space

The list shows for each backup the size of its content, which is what you get back when you restore it.

Above the list, Macro Deck shows how many backups there are, how many of each kind (made by hand, on a
schedule, before an update, as a safety backup before a restore, or imported) and how much disk space
all backups use together. That is less than the sum of the sizes, because backups share the content that
did not change between them.

Deleting a backup, by hand or through **Keep latest**, frees only the content no other backup still
needs.

## Download a backup

Use **Download** in a backup's menu to save it as a `.macroDeckBackup` file, for example to keep a copy
somewhere else or to move to another computer. In the Macro Deck app you choose where to save it; in a
browser it goes to your downloads.

Macro Deck first puts the backup together as one file and shows how far it is. This takes about as long
as making a full backup and needs free disk space for the whole file. No other backup, restore or check
can run until the file is ready. For a backup of several gigabytes, download it in the Macro Deck app: a
browser has to hold the whole file in memory first.

A downloaded file is complete on its own. It is the copy to keep somewhere else, because the backups in
the list share their content with each other.

A backup marked **Needs recovery key** asks for its recovery key before it is downloaded.

## Open the backups folder

**Open folder** shows the folder the backups are stored in, on the computer Macro Deck runs on. The
button is only there in the Macro Deck app on that computer.

The files in that folder belong together and are not single backups: unchanged content is stored once and
shared by every backup in the list. Do not copy, move or delete single files there. To keep a backup
somewhere else, download it.

## Check a backup

**Check backup** in a backup's menu reads the whole backup and compares it with what was stored. If
everything is readable, Macro Deck says that the backup is intact. For a backup that was made with
another recovery key, Macro Deck asks for that key first.

If some content can no longer be read, for example after a disk error, the backup is marked **Damaged**
in the list, together with every other backup that needs the same content. Create a new backup: Macro
Deck stores the missing content again from your current data, and the mark disappears from every backup
whose content is complete again. A file that no longer exists in your data, or that has changed since,
cannot be brought back this way.

A backup can also be damaged beyond repair: an imported backup file that was changed, or a backup whose
own list of files can no longer be read. Macro Deck says that it cannot be repaired. A new backup does
not fix it, so delete it and create a new one.

## Limits

- A single file can be up to 2 GB, and a backup can hold almost 200,000 files. Macro Deck refuses to start
  a backup that would exceed this and says so.
- A backup can be downloaded as a file if its content is up to 32 GB. A larger one stays restorable on
  this installation.
- A `.macroDeckBackup` file of up to 32 GB can be imported. Importing keeps a copy of the file, and
  restoring it unpacks it once more, so plan free disk space for about twice the file's size.
- Restoring also needs space for the safety backup and for your database while it is being replaced. Macro
  Deck checks the drive your data folder is on before it unpacks anything, and refuses the restore if there
  is not enough space.

## The recovery key

Backups are encrypted with a recovery key. Without it, a backup can only be restored on the installation
that made it. Show it in **Settings > Backups > Recovery key** with **Show recovery key** and keep it
somewhere safe, separate from your backups. The key is only shown in the Macro Deck app on the computer Macro
Deck runs on, not when you sign in from a browser.

When Macro Deck shows a newly created key, the window stays open until you tick that you have stored the key
and choose **Done**, also during the first setup.

Saving the recovery key also lets Macro Deck protect the passwords and sign-ins it stores with your system's
password storage. Until then, a copy of the data folder is enough to read them, and Macro Deck shows **Save
your recovery key** under notifications each time it starts. Choose **Open settings** there to get to the key.

Saving the key does not protect the data folder of a portable installation, which stays readable so that it
works on another computer, or on a system where no password storage is running. Portable installations, and
Linux systems without libsecret, do not show the reminder.

When you regenerate the recovery key, backups made before that still need the old key. The first backup
after that stores everything once more, because backups made with different keys share no content. The
older backups keep their disk space until the last of them is deleted.

After [resetting Macro Deck](/guide/troubleshooting/#i-lost-my-recovery-key), the backups of the previous
installation stay in the list. They still need their own recovery key, and Macro Deck never removes them
automatically. Delete them yourself when you no longer need them.

If Macro Deck can no longer read the stored recovery key, **Recovery key** says so. Choose **Create new
recovery key** in the Macro Deck app on that computer to make a new key and save it right away. Otherwise the
next backup creates one, and **Recovery key** says that the key has never been shown. Either way, keep the
new key as well: backups made before still need the key you saved earlier.

## Restore a backup

1. Open the backup's menu and choose **Restore…**.
2. Choose what to restore. Anything you select replaces the same data on this installation.
3. Confirm with **Restore**.

Some parts depend on others, so selecting one also selects what it needs. You can clear those again, and
the dialog then explains what will not work.

Integrations, app settings and accounts depend on each other: the integrations hold the keys that protect
the HTTPS certificate in the app settings and the sign-in and pairing keys of the accounts. Profiles,
scripts, automations and plugins need integrations, and accounts need profiles. So selecting any of these
groups also selects integrations, app settings and accounts, and with them profiles, plugins, variables and
icons. Clear what you do not want to replace. If you leave out one of integrations, app settings and
accounts and the backup was made on another computer or some time ago, everyone may be signed out, devices
may have to be paired again, or HTTPS may have to be set up again.

Restoring **Accounts and devices** brings back the username and password from the backup, even if you changed
them since. Every device and browser is signed out, including those you signed in after the backup, so sign
in again with that username and password. The Macro Deck app on the computer it runs on opens without signing
in, and AI clients you connected keep their access. A device you removed after the backup is in the list
again, but has no access until someone signs in on it.

Restoring **Integrations and secrets** also brings back the recovery key from that time. If you made a new
recovery key since, Macro Deck tells you after the restore. In the Macro Deck app on that computer, open
**Settings > Backups > Recovery key** and choose **Create new recovery key**, or **Keep this key** if you
still have the earlier key. Keep your other recovery keys as well: backups made with them still need them.

Restoring **Plugins** brings back Developer tokens you revoked after the backup. Revoke them again.

A backup from another computer that was made with a version before Macro Deck 3.0.0-beta.5 has no pairing
key, so devices have to be paired again after restoring it.

Imported fonts belong to **Icons, icon packs and fonts**. Restoring that group from a backup made before
Macro Deck could import fonts removes the fonts you imported since.

Imported [themes](/guide/themes/) belong to **App settings**. A version of Macro Deck without themes can't
restore a backup that contains an imported theme. Themes you installed from the Store belong to **App settings** too
and come back as Store themes.

What you installed from the Store is restored when you restore **Icons, icon packs and fonts**, **Plugins**
and **Profiles and decks** together, so icon packs from the Store come back as Store packs. If you clear one
of them, Macro Deck keeps what this installation knows about its Store installs. An icon pack that comes back
as an ordinary icon pack, for example on a new installation from a backup made before Macro Deck 3.0.5,
becomes the Store pack again when you install it from the Store again: it keeps its icons on your buttons,
and no second pack is added.

The restore is applied the next time Macro Deck starts. The installed app restarts on its own. Before that,
Macro Deck checks the backup you chose (step 1 of 2) and then makes a backup marked **Safety backup** (step 2
of 2), so you can go back.

A backup from a newer version of Macro Deck that stores its data in a way this version does not know cannot
be restored. Macro Deck says so while it checks the backup, before anything changes; update Macro Deck
first, then restore it. A backup whose data this version cannot convert, for example because the backup is
damaged, is refused the same way and says that it cannot be restored with this version.

A backup made on Linux can hold two files whose names differ only in upper and lower case. On a drive that
does not tell them apart, which is the normal case on Windows and macOS, one would replace the other, so
Macro Deck refuses to restore such a backup there. It still restores on Linux.

If the restore cannot finish, for example because Macro Deck was closed while it was being applied, Macro
Deck puts your data back the way it was before the restore and shows a **Restore failed** notification.
Nothing from the backup is kept, so start the restore again. If the notification asks you to restart, some
data has not been put back yet: restart Macro Deck and it finishes the job.

## Restore a backup from another computer

1. On the other computer, use **Download** on the backup you want, and note that installation's recovery
   key.
2. On this computer, choose **Import backup** in **Settings > Backups** and pick the `.macroDeckBackup`
   file.
3. Macro Deck asks for the backup's recovery key. Enter the other installation's key and choose
   **Continue**. A wrong key is rejected and you can try again.
4. Choose what to restore and confirm.

Backups this installation cannot open on its own are marked **Needs recovery key** in the list. Choose
**Restore…** on one of them to enter its key.

:::caution[The recovery key changes with the restore]
Restoring integrations from another installation also brings its recovery key along: afterwards, this
installation uses the key you just entered. Backups this installation made before, including the
**Safety backup** made just before the restore, still need its previous recovery key. Save that key
before you restore.

If Macro Deck asks for a recovery key when it starts after such a restore, enter the other installation's
key.
:::
