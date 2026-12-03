# Quick Exclude

A small Windows 10 program for managing Microsoft Defender path exclusions without digging through Windows Security.

![Exclusions tab](Screenshots/Exclusions.png)

## Features

- Add a folder or file by pasting its path or browsing to it
- View and remove current path exclusions
- Export exclusions to a plain text file
- Import from a file, either merging with or replacing the current list
- Review every import change before it is applied
- Drag a folder onto the program to open it with the path filled in

## Requirements

- Windows 10 with Microsoft Defender Antivirus
- .NET Framework 4 and Windows PowerShell (both included with Windows 10)
- Administrator rights

There are no third-party dependencies.

## Installation and building

No ready-made executable is provided, so build it once on your own PC:

1. Download or clone this repository.
2. Open the `Source` folder and run `Build.bat`.
3. `Quick Exclude.exe` appears in the folder above `Source`. Move it wherever you like.

The script uses the C# compiler at `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`.

## Usage

Run `Quick Exclude.exe` and accept the User Account Control prompt.

### Exclusions

Paste a path, or choose **Folder...** or **File...**, then click **Add exclusion**. Quotes from *Copy as path* are removed for you. To remove one, select it and click **Remove selected**.

### Import and export

![Import and export tab](Screenshots/Import%20and%20export.png)

**Export to file...** saves one path per line. Lines starting with `#` are comments.

```text
# Quick Exclude: Microsoft Defender path exclusions, one per line
C:\Projects\Build
D:\Audio\Plugins
%ProgramData%\Example
```

Choose how to import:

| Mode        | Result                                                      |
|:-----------:| ----------------------------------------------------------- |
| **Merge**   | Adds paths from the file and keeps existing exclusions      |
| **Replace** | Makes path exclusions match the file and removes all others |

A preview lists what will be added, removed or skipped. Only import files you trust, because Defender does not scan excluded locations. A file with no usable paths changes nothing.

`Ctrl+Tab` and `Ctrl+Shift+Tab` switch tabs.

## Configuration

There are no settings files. Quick Exclude manages path exclusions only; process, extension and IP address exclusions are left alone.

## Project structure

| Path                        | Purpose                                                       |
|:---------------------------:| ------------------------------------------------------------- |
| **Source/Quick Exclude.cs** | Program source                                                |
| **Source/Build.bat**        | Build script                                                  |
| **Source/app.ico**          | Application icon                                              |
| **Source/Make Icon.py**     | Regenerates the icon (optional; needs Pillow and ImageMagick) |
| **Screenshots**             | Images used in this file                                      |

## How it works

The list is read from Defender's WMI provider. Changes are made with Microsoft's `Add-MpPreference` and `Remove-MpPreference` cmdlets in a hidden PowerShell process.

## Troubleshooting

- **Defender did not apply every change:** Tamper Protection or group policy may be controlling exclusions on this PC.
- **Error box:** press `Ctrl+C` to copy the details.
- **The program is blocked or flagged:** check **Windows Security > Virus & threat protection > Protection history** for the reason.

## Support My Work

Donations are optional, and there is no expectation to give. If you find my tools useful and want to say thanks, these are the easiest ways to do it:

- [Ko-fi](https://ko-fi.com/caskexe)
- [Buy Me a Coffee](https://buymeacoffee.com/caskexe)
- [PayPal](https://www.paypal.com/donate/?hosted_button_id=TGX3Q6GHFVZXU)

**Crypto**

- Litecoin (LTC): `MLopHqV7ZBXW67ey4DPMhGWGa3pGan5ZSJ`
- Bitcoin (BTC): `3GaR1skLQapxSvaCSMaJNvQr9QD3rbp1AR`

**Music**

If you enjoy synthwave, retrowave or 80s pop, you can listen to and buy my music on Bandcamp:

- [HELIXIRx](https://helixirx.bandcamp.com/)
- [Empty Triangles](https://emptytriangles.bandcamp.com/)
- [Sunsetron](https://sunsetron.bandcamp.com/)
