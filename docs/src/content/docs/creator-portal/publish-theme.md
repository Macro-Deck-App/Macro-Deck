---
title: Publish a theme
description: Create a version, upload the .macroDeckTheme and submit it for review.
---

A theme needs no repository. The version is the file you upload.

```text
Start this version  ->  upload .macroDeckTheme  ->  Add to submission  ->  Submit for Review
```

## 1. Export the theme

[Make the theme](/guide/themes/#make-your-own-theme) in Macro Deck. In the **Theme editor**, fill in the name, author,
version and description, and pick an **Image in the library**, for example a screenshot of a deck with your theme.
Then choose **Export** under **Library > Themes**. You get a `.macroDeckTheme` file.

Look at a few pages in every mode your theme offers before you export. Macro Deck does not check whether text stays
readable on your colors.

A theme from the Store can't be exported. Only publish pictures and icons you are allowed to share.

### Size limits

| What | At most |
| --- | --- |
| Package | 32 MB, 64 MB unpacked |
| Files in the package | 508 |
| One picture | 8 MB |
| All pictures the theme uses | 30 MB |
| Library image and background images | 4096 pixels on the longest edge |
| Icons | 512 pixels on the longest edge |

The Store adds its certificate files and the signature when it signs the theme, so a package has to stay a little below
the 32 MB and 64 MB: leave 64 KB free.

Themes exported by Macro Deck already have the right picture formats and sizes. If you
[pack the file yourself](/guide/themes/#import-and-export), icons have to be PNG, and the other pictures PNG or JPEG.

## 2. Create the Project

Create a Project of type **Theme** and fill in [General Information](/creator-portal/projects/#store-listing). Before you
can submit, the Project needs:

- an **Icon** and at least one screenshot under **Images**,
- a choice under **AI**: **No AI** or **Pictures created with AI**. A theme file has no field for this, so you always
  state it here.

The Package ID is not the `id` in `theme.json`. The Store knows the theme by its Package ID, and the two don't have to
match.

## 3. Start a version

Open **Releases**, enter a version such as `1.0.0` and a changelog, and select **Start this version**. Only one version
can be open at a time.

## 4. Upload the package

Drop the `.macroDeckTheme` on the upload area or choose it. The portal then shows whether the theme is dark, light or
both, what it is based on, and its pictures and icons. Colors are not shown. Until the version is submitted, you can
replace the file.

A package Macro Deck could not install is refused with the reason:

| Problem | Fix |
| --- | --- |
| The theme id belongs to a built-in theme | Give the theme an `id` of its own. |
| The package is already signed | Upload the file as Macro Deck exported it. |
| A picture is missing, damaged, too large or in another format | Choose the picture again in the editor and export. |
| A file is not used by the theme, or not listed in `manifest.json` | Import the theme into Macro Deck and export it again. |

The portal is stricter than Macro Deck in a few places. Macro Deck leaves out a picture it can't read, for example, while
the portal refuses the package, so that everyone gets the theme you designed.

## 5. Submit

Select **Add to submission**, then **Submit for Review** in the Project header. Continue with
[Review and release](/creator-portal/review/).

## Release an update

Change the same theme in the editor, raise its version and export it again. Then **Start this version** with a higher
version, for example `1.1.0`, upload and submit. A declined version stays editable: replace the file and submit it again.

An update replaces the theme for everyone who installed it from the Store. Copies they made of it stay as they are.
