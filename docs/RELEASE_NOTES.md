A step-by-step teaching tool for B-trees, B+ trees and B* trees. Insert, delete,
search and range search all play out one step at a time, with a plain-English
explanation of each step.

## Download

| Your computer | File |
|---|---|
| Windows 10 or 11 (64-bit) | `BTree-Step-Visualizer-<version>-windows-x64.zip` |
| Mac with Apple silicon (M1 or newer) | `BTree-Step-Visualizer-<version>-macos-arm64.zip` |
| Linux (64-bit) | `BTree-Step-Visualizer-<version>-linux-x64.zip` |

There is no build for Intel Macs; on one of those, run it from source (see the
end of this page).

You don't need Python. Unzip the file and start the app:

- **Windows:** open the `BTree Step Visualizer` folder and double-click
  `BTree Step Visualizer.exe`. Keep the exe inside its folder; it needs the
  files next to it.
- **macOS:** drag `BTree Step Visualizer.app` into Applications (or anywhere)
  and open it.
- **Linux:** open the `BTree Step Visualizer` folder and run
  `./"BTree Step Visualizer"`.

## The first time you open it

The app isn't signed with a paid developer certificate, so your OS will warn
you the first time. That's expected for a student project, and you only have
to get past it once.

**Windows (SmartScreen):** "Windows protected your PC" appears. Click
**More info**, then **Run anyway**.

**macOS (Gatekeeper):** you'll see a message that Apple could not verify the
app. Click **Done**, then open **System Settings → Privacy & Security**, scroll
down to the message about "BTree Step Visualizer" and click **Open Anyway**.
Confirm, and the app opens. If you're comfortable with Terminal, this does the
same thing:

```bash
xattr -dr com.apple.quarantine "/Applications/BTree Step Visualizer.app"
```

**Linux:** if the file won't start, make it executable with
`chmod +x "BTree Step Visualizer"`.

## Running from source instead

See the README: https://github.com/PraveshAryal03/BTree-Annotated-Visualization#run-it-from-source

Changes in this version are listed in
[CHANGELOG.md](https://github.com/PraveshAryal03/BTree-Annotated-Visualization/blob/main/CHANGELOG.md).
