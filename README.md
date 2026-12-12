# HowHourInGames

Track how much time you spend in games and other Windows apps, including games outside Steam. HowHourInGames runs in the system tray and saves your stats locally.

## Getting started

1. Run `HowHourInGames.exe`. No main window opens.
2. Click the clock icon near the Windows clock. If you can't see it, click **Show hidden icons** (⌃).
3. If the menu opens in Russian, select **Язык → English**.
4. Choose **Add EXE…** and select the game's executable. If you use a launcher, pick the file that stays running while you play.
5. Start the game as usual. **Tracking** means the timer is running.

![Tray menu showing an active timer for java.exe](docs/tray-menu.png)

## Checking your playtime

Hover over a game in the tray menu to see its stats in hours, minutes, and seconds.

![Playtime breakdown for java.exe](docs/playtime.png)

| Timer | What it shows |
| --- | --- |
| **Session** | Time tracked since the game started. Resets when the game closes. |
| **Today** | Time tracked since local midnight. |
| **Total** | Time tracked across all sessions. |

For example, the screenshot shows 22 seconds in the current session and 8 minutes 28 seconds today.

## Tray controls

- **Only count time in the active window** pauses the timer when you switch to another app. Leave it unchecked to count background time too.
- **Start with Windows** launches the tracker when you sign in. Keep the EXE in the same folder after enabling this option.
- **Language** switches between English and Russian. Your choice is saved automatically.
- **Remove from list** removes the selected game and its saved stats after confirmation. The game files stay on your computer.
- **Exit** saves your stats and stops tracking until you run HowHourInGames again.
