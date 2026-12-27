# Merc Profile Editor

**A free, open-source Windows application for visually customising the gaming keypad mappings of the Ideazon / SteelSeries Merc keyboard when used with the Merc USB Adapter.**

Merc Profile Editor provides a graphical alternative to manually editing firmware configuration files. Users can create profiles, customise individual gaming keys, assign keyboard shortcuts and generate a firmware-compatible `Profiles.h` file.

The editor was developed as a companion to the [ZBoard / SteelSeries Merc USB Adapter](https://github.com/MatWalshAU/ZBoard-SteelSeries-Merc-USB-Adapter) project.

**Current version:** v1.0  
**Platform:** Windows 10/11 x64  
**Firmware compatibility:** Merc USB Adapter v1.2  
**License:** GPL-3.0

## Overview

The original Merc keyboard features a dedicated 34-key gaming keypad with an unusual layout that remains useful for gaming.

The Merc USB Adapter restores the keyboard's functionality on modern computers without requiring the original Z Engine drivers.

Merc Profile Editor makes customising the gaming keypad easier by providing a visual representation of the keys and allowing users to configure their assignments without manually writing C++ code.

The editor runs independently of the keyboard and adapter. You can prepare and save profiles without having the hardware connected.

## Screenshot

<!-- Add the application screenshot here once uploaded. -->

## Features

### Visual Key Mapping

- Interactive representation of all 34 gaming keypad keys.
- Click a key to view its default and current assignments.
- Customised keys are highlighted.
- The selected key has a distinct selection outline.
- Restore individual keys to their default mappings.

### Profile Management

- Create custom profiles.
- Rename existing profiles.
- Duplicate profiles and their assignments.
- Delete unwanted profiles.
- Reorder profiles using Move Up and Move Down.
- Profile names support up to 14 characters.
- The built-in Default profile is protected.

Custom profiles inherit the Default mappings unless a key has been explicitly overridden.

### Key Assignments

Choose assignments from categorised lists covering:

- Letters and numbers.
- Function keys.
- Navigation and editing keys.
- Symbols and punctuation.
- Numeric keypad operators.
- Common application and Windows shortcuts.
- Modifier combinations.

The editor also supports capturing keyboard input directly.

For example, a gaming key can be assigned:

- Up Arrow
- F5
- Ctrl+C
- Ctrl+Shift+G
- Alt+Left Arrow
- Shift+=

Custom modifier combinations do not need to exist in the predefined assignment catalogue.

### Saving and Loading

Profiles can be saved to portable JSON files and loaded again later.

The editor also automatically remembers the current working profiles between application sessions.

Additional features include:

- Validation of imported profile files.
- Protection against invalid or incomplete profile data.
- Preservation of invalid session files for recovery.
- Remembering the application's previous window position and size.

### Firmware Export

The editor generates a `Profiles.h` file compatible with the Merc USB Adapter firmware v1.2 profile system.

The generated file contains:

- Custom profile names and ordering.
- Gaming-key input HID identifiers.
- Output HID key assignments.
- Modifier combinations.
- Profile override arrays.
- Automatically calculated profile counts.

Keys without custom assignments continue to inherit their Default mappings.

The generated header can be incorporated into the adapter firmware and compiled using the normal Teensy development environment.

## Download and Installation

Download the Windows executable from the repository's **Releases** section.

The application is distributed as a self-contained Windows x64 executable.

1. Download `MercProfileEditor.exe`.
2. Place it in a folder of your choice.
3. Run the executable.

No installer or separate .NET runtime installation is required.

### Windows Security Warning

The executable is not digitally signed.

Depending on your Windows security settings, Microsoft Defender SmartScreen may display a warning when launching the application.

Only run software you trust. The complete source code is available for inspection and independent compilation.

## Using Merc Profile Editor

### 1. Select or Create a Profile

Select an existing custom profile from the Profiles panel.

Alternatively, click **Add** to create a new profile.

The Default profile cannot be modified.

### 2. Select a Gaming Key

Click a key on the graphical keyboard.

The Key Assignment panel displays:

- Selected Key
- Default Mapping
- Current Assignment

Keys with custom assignments are highlighted.

### 3. Choose an Assignment

There are two methods.

**Method A: Assignment Catalogue**

1. Select an Assignment Category.
2. Select the desired Assignment.
3. Click **Apply Assignment**.

**Method B: Keyboard Capture**

1. Click **Capture Key**.
2. Press the desired key or key combination.
3. Review the captured assignment.
4. Click **Apply Assignment**.

Press Escape while capturing to cancel the operation.

Capturing a key does not immediately change the profile. The assignment is saved only when Apply Assignment is clicked.

### 4. Restore a Key

Select a customised key and click **Restore Default**.

This removes the override for that key, returning it to its original mapping.

### 5. Save Your Profiles

Click **Save Profiles** to export your current custom profiles to a JSON file.

Use **Load Profiles** to restore a previously saved configuration.

Loading a file replaces the current custom profiles after validation and confirmation.

The protected Default profile remains unchanged.

### 6. Export Firmware Configuration

When your profiles are ready:

1. Click **Export Profiles.h**.
2. Choose where to save the generated file.
3. Open your Merc USB Adapter firmware project.
4. Back up the existing `Profiles.h`.
5. Replace it with the generated file.
6. Compile the firmware.
7. Upload the compiled firmware to your Teensy using the normal firmware upload process.

**Important:** The editor does not directly program the Teensy.

Changes made in the editor will not affect the connected keyboard until the generated configuration has been compiled into the firmware and uploaded.

For firmware instructions, see the [Merc USB Adapter repository](https://github.com/MatWalshAU/ZBoard-SteelSeries-Merc-USB-Adapter).

## Compatibility

### Supported Environment

| Component | Compatibility |
|---|---|
| Operating system | Windows 10/11 x64 |
| Application framework | .NET 10 |
| Distribution | Self-contained executable |
| Adapter firmware | v1.2 |
| Gaming keypad | 34 mapped gaming keys |
| Configuration output | `Profiles.h` |

### Keyboard Compatibility

Development and testing were performed using an **original Ideazon Merc keyboard**.

Compatibility with the later SteelSeries-branded Merc keyboard has not been verified.

Although the keyboards are closely related, their USB device identifiers or HID mappings may differ.

The editor uses the input mappings established during development of the original Ideazon Merc USB Adapter.

Users working with other keyboard variants should verify compatibility before relying on generated configurations.

### Firmware Compatibility

The generated `Profiles.h` format has been tested against Merc USB Adapter firmware v1.2.

Compatibility with earlier firmware versions or future changes to the profile system is not guaranteed.

## Known Limitations

### Keyboard Capture

Keyboard capture uses standard Windows keyboard input handling.

Some keys and combinations may be intercepted by Windows before the application receives them.

Examples include:

- Windows key combinations.
- Win+L.
- Ctrl+Alt+Delete.
- Alt+Tab.
- Certain screenshot shortcuts.

These limitations do not necessarily prevent the corresponding HID assignments from being configured through the assignment catalogue.

Keyboard layouts can also affect how punctuation and symbols are interpreted. The current punctuation mappings are primarily based on a US-style keyboard layout.

### Duplicate HID Assignments

Some catalogue entries represent the same underlying HID key and modifier combination.

For example, a navigation key and a presentation shortcut may produce identical output.

When loading saved assignments, the editor may display a different friendly name for an equivalent HID combination.

The underlying firmware assignment remains unchanged.

### Firmware Programming

The application generates configuration files only.

It does not provide:

- Direct firmware flashing.
- Live key remapping on the connected adapter.
- Automatic detection of the connected Merc keyboard.
- Firmware installation or updates.

## Building from Source

Merc Profile Editor is developed using:

- C#
- WPF
- .NET 10
- Visual Studio Community 2026

### Requirements

- Windows development environment.
- Visual Studio with .NET desktop development support.
- .NET 10 SDK.

### Build Instructions

1. Clone or download this repository.
2. Open the solution in Visual Studio.
3. Restore project dependencies if prompted.
4. Select the Release configuration.
5. Build the solution.

To produce a standalone executable, use the included Visual Studio publishing configuration or create a folder publish profile with:

| Setting | Value |
|---|---|
| Configuration | Release |
| Runtime | win-x64 |
| Deployment mode | Self-contained |
| Single file | Enabled |
| Trimming | Disabled |

The published application includes the required .NET runtime.

## Testing

The editor has undergone functional testing covering:

- Profile creation, deletion, duplication and reordering.
- Default profile protection.
- Gaming-key selection and assignment.
- Ordinary HID keys and modifier combinations.
- Keyboard capture and cancellation.
- JSON saving, loading and validation.
- Automatic session restoration.
- Window position restoration.
- Firmware header generation.
- Standalone Windows executable operation.

### Hardware Verification

A generated `Profiles.h` was successfully compiled with Merc USB Adapter firmware v1.2 and uploaded to a Teensy 4.1.

The following mappings were physically verified:

| Gaming key | Custom assignment |
|---|---|
| W | Up Arrow |
| S | Ctrl+Shift+G |

Testing also confirmed correct modifier release and restoration of the original mappings when switching back to the Default profile.

This verifies the configuration generation workflow for the tested assignments. It does not constitute exhaustive testing of every possible HID combination.

## Related Project

**[ZBoard / SteelSeries Merc USB Adapter](https://github.com/MatWalshAU/ZBoard-SteelSeries-Merc-USB-Adapter)**

The hardware and firmware project that restores the original Merc keyboard's functionality on modern computers.

The adapter firmware, hardware documentation and enclosure designs are maintained separately from this editor.

## License

Merc Profile Editor is intended to be released under the **GNU General Public License v3.0 (GPL-3.0)**.

See the repository's `LICENSE` file for the complete license terms.

## Development

Merc Profile Editor is a community-focused project developed to make customising the Merc gaming keypad more accessible.

The project was developed with assistance from Microsoft Copilot, including code generation, review, documentation and iterative testing.

All generated code was incorporated into the project through an incremental development and testing process.

Feedback, bug reports and contributions are welcome through GitHub Issues.
