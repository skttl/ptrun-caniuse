# Can I Use

PowerToys Run plugin which searches [caniuse.com](https://caniuse.com/) and shows browser support.

The plugin also searches the CSS properties, HTML elements, and JS APIs that caniuse.com lists on top of the GitHub feature database.

![Code_I8YObdOujG](https://github.com/user-attachments/assets/0be4dcfc-7296-4e47-9701-097661f15425)

## Usage

1. Open PowerToys Run (default shortcut is <kbd>Alt+Space</kbd>).
2. Type `caniuse` followed by your search query, for example `caniuse accent-color`.
3. Select a search result and press `Enter` to open it in the browser.

The title shows global support: full support, and partial support when it is not zero. The subtitle shows the selected browsers and a short description.

## Settings

Open PowerToys settings, then PowerToys Run, then this plugin.

- **Show browser support** — pick which browsers appear in the subtitle.
- **All tracked users** — on by default. The percentage is of browsers caniuse tracks. Off, everyone else counts as unsupported.
- **Only versions above % usage** — default `0.5`, matching caniuse's **Default: > 0.5% usage** set. A version counts only when its share is strictly above this value. `0` counts every version.
- **Maximum number of results** — how many matches to show.
- **Refresh caniuse.com data if older than** — cache lifetime in days. The default is 14.

The first search after the cache expires downloads the feature database and the caniuse.com index. That can take a few seconds.

## Installation

### Via [ptr](https://github.com/8LWXpg/ptr)

```shell
ptr add CanIUse skttl/ptrun-caniuse
```

### Manual install

1. Download the latest release from the releases page.
2. Extract the zip into `%LOCALAPPDATA%\Microsoft\PowerToys\PowerToys Run\Plugins`.
3. Restart PowerToys.

## Acknowledgments

- [Henrik Lau Eriksson](https://github.com/hlaueriksson) — [Visual Studio template for PowerToys Run plugins](https://github.com/hlaueriksson/Community.PowerToys.Run.Plugin.Templates)
- [Nick](https://github.com/N0I0C0K) — release workflow ideas from [PowerTranslator](https://github.com/N0I0C0K/PowerTranslator)
- [caniuse.com](https://caniuse.com/) and [web-features](https://github.com/web-platform-dx/web-features/) — support data
