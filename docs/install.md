# ⁕ how to install ⁕

<sub>✧ step by step (◕‿◕)✿</sub>

---

## ✦ requirements

-   **Windows 10/11**
-   **.NET 10 SDK**
-   **Windows App SDK runtime** (the WinUI template uses 2.7.x)
-   **WebView2 evergreen runtime** (usually already on Windows)
-   **configs/settings.json** setup with your app id from [Discord Developer Portal](https://discord.com/developers/applications)

---

## ⋆ clone & run the WinUI app

```bash
git clone https://github.com/mntbliss/leaftube-.git
cd leaftube-
dotnet restore leaftube.csproj
dotnet run --project leaftube.csproj -p:Platform=x64
```

Visual Studio: open `leaftube.sln`, set platform to **x64**, pick the **leaftube** profile, then F5. This app runs unpackaged, so do not use a Package / MSIX profile.

<sub>※ first run restores nuget packages, then opens the native window ※</sub>

---

## 🌸 config

edit **`configs/settings.json`**.

<sub>♡ if you have any questions dm on discord `@mntbliss` ♡</sub>
