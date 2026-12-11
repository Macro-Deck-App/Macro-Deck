---
title: HTTP requests
description: Call webhooks and web APIs from a button or an automation, and keep values from the response in variables.
---

The **HTTP** integration sends web requests. Use it to trigger a webhook, call the API of a device or service
on your network, or fetch a value from the web and show it on a button. It is always there, with nothing to
set up.

## Examples

### Trigger a webhook from a button

1. Add **Send HTTP Request** to the Short Press of a button.
2. Set **Method** to `POST` and paste the webhook address into **URL**.
3. Set **Body type** to `json` and write the payload in **JSON body**, for example `{"event": "button"}`.

The action fails when the server answers with a status outside **Expected status**, which is `2xx` by
default.

### Send a webhook when you go live

1. Create an automation with the OBS event **Streaming Started**.
2. Add **Send HTTP Request** with **Method** `POST` and the webhook address in **URL**.
3. Add a **JSON body** if the service needs one.

### Call a local API that needs a token

1. Add **Send HTTP Request** and enter the API address in **URL**, for example
   `http://192.168.1.20:8080/api/lights/toggle`.
2. Set **Authentication** to `bearer` and paste the token into **Password / token**.
3. For an API key in its own header, choose `header` instead and enter the **Header name**, for example
   `X-Api-Key`.

Macro Deck stores **Password / token** encrypted. Values you type into **Headers** are stored as plain text
and travel inside exported profiles, so keep secrets out of them.

### Show a value from an API on a button

1. Add **Get JSON Value** to a button and enter the **URL**.
2. In **JSON path**, point to the value, for example `data.items[0].name`. `$` takes the whole response.
3. In **Save to variable**, enter a new name such as `followers`.
4. Show it in the label with `{{ vars.followers }}`.

To keep it current, run the action from an automation with the **Schedule** event **Every X**.

### Check whether a device answers

1. Add **Send HTTP Request** with the device's address in **URL**.
2. Set **Expected status** to `any`, so the action does not fail on an error status.
3. In **Captures**, add the variable `device_status` with the selector `$status`, and `device_ok` with `$ok`.
4. Use `device_ok` in a condition or a label. It is `true` whenever the device answers, and `false` with
   `device_status` at `0` when it cannot be reached.

## Actions

| Action | What it does |
| --- | --- |
| **Send HTTP Request** | Sends a request and can save parts of the response into variables. |
| **Get JSON Value** | Fetches a URL and saves one value of the JSON response into a variable. |
| **Set JSON Value** | Writes a value at a path in JSON and saves the result into a variable. |
| **Remove JSON Value** | Removes the value at a path in JSON and saves the result into a variable. |
| **Count JSON Items** | Saves the number of items in an array, or of properties in an object, into a variable. |
| **Append to JSON Array** | Adds an item to the end of an array in JSON and saves the result. A missing array is created. |

The four JSON actions work on JSON you already have. Insert a variable in **JSON** to use the JSON stored
in it, for example a response you saved with `$body`.

### Send HTTP Request settings

| Setting | What it does |
| --- | --- |
| **Method** | `GET`, `POST`, `PUT`, `PATCH`, `DELETE`, `HEAD`, `OPTIONS` or `QUERY`. `GET` by default. |
| **URL** | The address. It must start with `http://` or `https://`. Accepts variables. |
| **Query parameters** | Added to the URL and encoded for you. Values accept variables, names do not. |
| **Headers** | Extra headers. Values accept variables, names do not. |
| **Authentication** | `none`, `basic` (**Username** and **Password / token**), `bearer` (a token) or `header` (a token in the header you name). |
| **Body type** | `none`, `json`, `form`, `text` or `multipart`. `multipart` uploads a **File to upload** next to the **Form fields**. |
| **Content type override** | Replaces the content type the body type would send. |
| **Expected status** | A code (`204`), a class (`2xx`), a range (`200-204`), a list (`200,201`), or `*` or `any`. Empty means `2xx`. |
| **Captures** | Variables to fill from the response. See below. |
| **Timeout** | How long to wait for an answer. 30 seconds by default, up to 5 minutes. |
| **Follow redirects** | On by default. |
| **Validate TLS certificate** | On by default. Turn it off only for a device on your own network with a self-signed certificate. |
| **Max response size (bytes)** | The most Macro Deck reads of the response. 262,144 bytes by default, up to 10 MB. |

In **Captures**, each entry is a variable name and a selector:

| Selector | Saves |
| --- | --- |
| `$status` | The status code |
| `$ok` | Whether the status matched **Expected status** |
| `$duration` | How long the request took |
| `$body` | The whole response body |
| `$truncated` | Whether the body was longer than **Max response size (bytes)** |
| `$headers` | All response headers |
| `$header:<name>` | One response header, for example `$header:Content-Type` |
| Anything else | A JSON path into the body, for example `data.items[0].name` |

A field of the body named like a selector, for example `status`, is reached with `$.status`.

## Troubleshooting

- **The URL must be an absolute http:// or https:// address.**: add `http://` or `https://` in front.
- **The server's TLS certificate was rejected.**: the device uses a self-signed certificate. Turn off
  **Validate TLS certificate** for that action if you trust the device.
- **The response status did not match what was expected.**: the server answered with an error, or with a
  status outside **Expected status**.
- **The value could not be saved into that variable. It may already exist with a different type.**: pick
  another variable name.
