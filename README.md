<div id="psnav-logo" align="center">
    <br />
    <img src="./res/logo.svg" alt="PSNav Logo" width="300"/>
    <h1>PSNav</h1>
    <h3>PSN Account Vault</h3>
    <h3>Utility to manage your multiple PSN accounts, purchases and more!</h3>
    <img src="./res/Screenshot-Main.png" alt="Main Window">
</div>

## Features

- **Accounts** - add PSN accounts using an NPSSO token and keep them all in one place.
- **Entitlements** - synchronize and browse games purchased on your accounts. Never buy the same game twice again!
- **Consoles** - import an entitlement database from your PS4/PS5 to get more detailed data about your purchases (e.g. DLCs, manifest URLs, expired entitlements, expiration dates, retention policies, membership).
- **Patches** - collect patch manifest URLs for the entitlements and submit the ones not yet sent to [prosperopatches.com](https://prosperopatches.com).
- **Synchronize with Backloggery** - easily add your digital games to the library to keep track of your gaming backlog.
- **Cross-platform** - works on Windows, Linux and macOS (Apple Silicon/Intel).

### Entitlement data sources and limitations

Entitlements can come from two sources, and they are **not equivalent**:

- **NPSSO token synchronization** - gets entitlements through the official mobile app's API (reverse-engineered).
  - It is convenient, but it returns only a partial set of data.
- **Console database import** - reads the `entitlement.db` (PS4) or `entitlement4.db` (PS5) file exported from a console.
  - Only this source guarantees full data coverage.
  - The PS4 database also includes PS5 entitlements.
  - It requires a **jailbroken** console.

For the most complete library, import the database from your console and use NPSSO synchronization to cover accounts you don't have console data for.

Profiles imported from a console can be linked to an account added with an NPSSO token, or to an offline account you create for this purpose.

Consoles registered via FTP are linked automatically when possible (see [Linking profiles to accounts](#linking-profiles-to-accounts)).

## Download

Prebuilt, self-contained single-file builds are published on the [Releases](https://github.com/RobbedColek/PSNav/releases) page. No installation or .NET runtime is needed.

| Platform | Build |
|---|---|
| Windows (x64) | `PSNav-win-x64.zip` |
| Linux (x64) | `PSNav-linux-x64.tar.gz` |
| Linux (ARM64) | `PSNav-linux-arm64.tar.gz` |
| macOS (Apple Silicon) | `PSNav-osx-arm64.tar.gz` |
| macOS (Intel) | `PSNav-osx-x64.tar.gz` |

Extract the archive and run `PSNav`.

The nightly build is regenerated automatically from the latest commit and may be unstable.

## Setup

### Accounts

1. Go to the `Accounts` view by clicking the PSN icon in the left sidebar.
2. Click the `+` button in the top-right corner of the window and choose `Add PSN Account`.
    - `Add Offline Account` creates a placeholder entry in the database that can later be linked to a profile imported from a console database.
3. In the dialog, open the URL in a browser where you're logged in to your PSN account.
4. Copy the JSON shown on the page and paste it into the dialog. It should look like this:
    ```json
    { "npsso": "<NPSSO_TOKEN>;", "expires_in": XXXXXX }
    ```
5. Click `Add account`.
6. Once the account is added, click the sync icon (tooltip: `Synchronize`) in the top-right corner.
7. The data is pulled from the API and saved in the local database.

### Consoles

#### Manually via file

1. Go to the `Consoles` view by clicking the gamepad icon in the left sidebar.
2. Click the `+` button in the top-right corner of the window and choose `Register manually via file`.
3. Enter a name for the console and the path to its `entitlement.db` or `entitlement4.db` file.
    - On a jailbroken console, the file can be found at `/system_data/priv/license`.
4. Click `Register`.
5. Once the console is registered, select it from the list.
6. For each profile, pick an account from the `Link to account...` dropdown in the `Account ID` column. See [Linking profiles to accounts](#linking-profiles-to-accounts).

#### Automatically via FTP

1. Go to the `Consoles` view by clicking the gamepad icon in the left sidebar.
2. Click the `+` button in the top-right corner of the window and choose `Register automatically via FTP`.
3. Enter a name for the console, its IP address and the port of its FTP server.
    - On a jailbroken console, start an FTP server (this is usually provided by your HEN).
4. Click `Register`.
5. Once the console is registered, select it from the list.
6. For each profile, pick an account from the `Link to account...` dropdown in the `Account ID` column. See [Linking profiles to accounts](#linking-profiles-to-accounts).

#### Linking profiles to accounts

Entitlements imported from a console are shown in the `Entitlements` view only for profiles linked to an account.

- When you register or synchronize a console **via FTP**, PSNav also reads the console's users and their license files and links each profile to its PSN account automatically. If you add the account later, the profile is linked as soon as the account exists.
- A link you made yourself is never overwritten by an import. You can also link or switch a profile manually by picking an account in its `Account ID` column.
- Unlinked profiles are highlighted and a warning above the profile list shows how many profiles still need to be linked. This includes profiles from imports done **manually via file**, which cannot reach the console to detect accounts.

#### Synchronizing

Use a console row's `Synchronize` button and choose `Synchronize automatically via FTP` to refresh it.

To update an existing console from an exported file, choose `Synchronize manually via file`.

### Synchronization with Backloggery

<div align="center">
    <img src="./res/Screenshot-Backloggery.png" alt="Synchronize with Backloggery">
</div>

PSNav can add your PS4/PS5 digital games to your [Backloggery](https://backloggery.com) library.

Only full games are included; DLCs, PS4 to PS5 upgrades, trials and PlayStation Plus games are skipped.

1. Go to the `Synchronize with Backloggery` view by clicking the cloud icon in the left sidebar.
2. Log in with your Backloggery username and password or paste the `log_token` cookie from your browser.
    - Your password is used only to log in and is not saved. PSNav stores the session token.
3. Click the search button to fetch your Backloggery library and compare it with your entitlements.
    - Games not found on Backloggery are checked automatically.
    - Games that may already be there (e.g. a physical copy, another platform or edition) are marked for manual review.
4. Use the checklist icon to change the selection or right-click games to ignore them in future synchronizations.
5. Click the pencil button to change a game's title, priority, status or Stealth Save before it is added.
6. Click the upload button to add the selected games to Backloggery.

Default priority, status, Stealth Save and how to handle games owned on both PS4 and PS5 can be changed in `Settings`, where you can also unlink your Backloggery account.

## Your data

Everything is stored locally in a SQLite database named `PSNav.db` inside the `PSNav` folder of your application data directory (`%APPDATA%\PSNav` on Windows).

Images for your entitlements are downloaded and stored in the database during synchronization, for a smoother browsing experience at the cost of a larger database and a slower first synchronization.

Account NPSSO tokens and Backloggery cookies are stored in that database as plain text, so keep the file private and don't share it.

## Building from source

Requires the [.NET 10 SDK](https://dotnet.microsoft.com/download).

The UI comes from the ColekUI git submodule, so clone with `--recursive` before building.

```bash
git clone --recursive https://github.com/RobbedColek/PSNav.git
git submodule update --init    # if you cloned without --recursive
dotnet run --project src/PSNav.csproj
```

To produce a single-file build for your platform:

```bash
dotnet publish src/PSNav.csproj -c Release -r win-x64 --self-contained true -o publish
```

Replace `win-x64` with `linux-x64`, `linux-arm64`, `osx-arm64` or `osx-x64` as needed.

## Disclaimer

PSNav is an unofficial tool and is not affiliated with or endorsed by Sony Interactive Entertainment.

"PlayStation" and "PSN" are trademarks of their respective owners.

Use it only with accounts you own, and at your own risk.

## License

Released under the [GNU General Public License v3.0](LICENSE).