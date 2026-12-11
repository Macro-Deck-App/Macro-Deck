---
title: Weather
description: Show the current weather and the forecast for your locations on the deck, with details on a press and variables for labels and automations.
---

The **Weather** integration shows the current weather and a forecast for the places you care about. Add the
**Weather** widget to your deck, press it for the full details, and use the weather in labels and
automations. The data comes from Open-Meteo, so you need no account or key.

## Set it up

1. Open **Integrations** and choose **Weather**.
2. Add a location. In **City**, enter a name such as `Berlin`. Macro Deck takes the first match.
3. Or leave **City** empty and enter **Latitude** and **Longitude** instead.
4. Choose the **Temperature unit**: **Celsius (°C)** or **Fahrenheit (°F)**.

Add one location for every place you want to see. Macro Deck updates the weather every 15 minutes.

## Examples

### Show the weather for your city

1. Add the **Weather** widget to a folder.
2. In its settings, pick the **Weather location**. **First available** uses your first location.
3. Under **Forecast days**, choose how many days to show, from 1 to 7.

### Show only the temperature on a small key

1. Add the **Weather** widget.
2. Under **Style**, choose **Compact**. The widget then shows the current temperature, the condition and
   today's high and low.
3. Turn off **Condition text** or **Location name** under **Display** to make it even simpler.

### Open the full forecast with a press

Pressing a **Weather** widget opens **Weather details**: the temperature and what it feels like, wind,
humidity, precipitation, sunrise and sunset, the next hours and the forecast for the coming days.

To open the details from any other button, add the action **Show weather details** and pick the
**Location**. A hardware deck has no screen for the dialog, so there the widget does nothing until you add an
action of your own. A Short Press action you add to the widget runs instead of the details.

### Put the temperature in a label

1. Add a button.
2. Set its label to `{{ vars.weather_temperature }}° {{ vars.weather_condition }}`.

### Get a reminder when it rains

1. Create an automation with the event **Variable Changed** watching `weather_condition`.
2. Add a filter **Changed to** *is* `Rain`.
3. Add **Show Macro Deck notification** with the message to take an umbrella.

## Widget settings

| Setting | What it does |
| --- | --- |
| **Weather location** | The location to show. **First available** picks the first one. |
| **Style** | **Forecast** shows the next days, **Compact** only today. |
| **Condition icon**, **Temperature**, **Condition text**, **Location name** | What the widget shows. |
| **Forecast** | Shows the forecast row. Only with the **Forecast** style. |
| **Animate icon** | Animates the weather icon. |
| **Forecast days** | How many days the forecast shows, 1 to 7. 5 by default. |

## Actions

| Action | What it does |
| --- | --- |
| **Show weather details** | Opens the **Weather details** dialog for a **Location** on the screen that ran the action. Without a location it shows the first one. |

## Variables

The variables follow your first location, in its temperature unit.

| Variable | Shows |
| --- | --- |
| `weather_temperature` | The current temperature |
| `weather_apparent_temperature` | What the temperature feels like |
| `weather_condition` | The condition, for example `Clear`, `PartlyCloudy`, `Rain` or `Snow` |
| `weather_high` | Today's high |
| `weather_low` | Today's low |
| `weather_is_day` | Whether it is daytime at the location |

`weather_condition` is one of `Clear`, `MainlyClear`, `PartlyCloudy`, `Overcast`, `Fog`, `Drizzle`, `Rain`,
`FreezingRain`, `Snow`, `SnowGrains`, `RainShowers`, `SnowShowers`, `Thunderstorm` or `Unknown`.

## Troubleshooting

- **No location found for "…"**: try another spelling, or enter the coordinates instead.
- **Could not reach the location search service. Try again or enter coordinates manually.**: the search is
  online. Check the connection, or enter **Latitude** and **Longitude**.
- The widget shows **No location**: add a location in the **Weather** integration first.
