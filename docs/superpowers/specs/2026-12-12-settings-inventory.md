# Settings panel inventory

Read-only inventory of the in-game settings panel of the Ritsu client (`client/`, osu! fork). Built from a static read of the source on 2026-12-12. Nothing was built, run or tested, and no source file was changed.

Conventions:

- Paths are relative to the repository root. `Sec/` means `client/osu.Game/Overlays/Settings/Sections/`.
- "Key" is the persisted setting as written in code (`OsuSetting.X`, `FrameworkSetting.X`, `OsuRulesetSetting.X`, `TaikoRulesetSetting.X`, `ManiaRulesetSetting.X`, `DebugSetting.X`), or a non-config bindable, or `action button`.
- "not read" in the Key column means the bound key was not traced; the label itself was read.
- Labels are shown as they appear in English. Localisation keys were resolved against `client/osu.Game/Localisation/`.
- Line numbers are the line of the `Caption =` (or `Text =` for buttons) unless stated otherwise.
- The last column of rows with a marker shows `NewFeatureId` or `ApplyClassicDefault` where present.

## Section order

Source: `client/osu.Game/Overlays/SettingsOverlay.cs:75-118`.

1. General (`GeneralSection`)
2. Ritsu (`ToriiSection`, header literal "Ritsu")
3. Skin (`SkinSection`)
4. Input (`InputSection`)
5. User Interface (`UserInterfaceSection`)
6. Gameplay (`GameplaySection`)
7. One section per ruleset that returns a settings subsection: osu! (`OsuRuleset`), taiko (`TaikoRuleset`), mania (`ManiaRuleset`). Headers are `ruleset.RulesetInfo.Name`; the name strings were not read.
8. Audio (`AudioSection`)
9. Graphics (`GraphicsSection`)
10. Online (`OnlineSection`). Not added when `Offline.RitsuOffline.Enabled` (`SettingsOverlay.cs:117`).
11. Ritsu local profiles (`LocalPrioritySection`). Header is `LocalPriorityPolicy.GAME_NAME` (value not read).
12. Maintenance (`MaintenanceSection`)
13. Debug (`DebugSection`)
14. April Fools only (`AfToggleSection`, inserted at index 9 when the date is 1 April, `SettingsOverlay.cs:113-114`). Its toggles are generated at runtime and are not listed.

Other settings-bearing code outside the Sections folder that is attached to these sections: `Overlays/Settings/UIThemeDropdownAndRestart.cs`, `Overlays/Settings/PotatoModeToggleAndRestart.cs`, `OsuGameBase.cs:998-1027` (input handler subsections), `LocalPriority/LocalPrioritySection.cs`, `Rulesets/Osu/UI/OsuSettingsSubsection.cs`, `Rulesets.Taiko/TaikoSettingsSubsection.cs`, `Rulesets.Taiko/ToriiTaikoSettings.cs`, `Rulesets.Mania/ManiaSettingsSubsection.cs`.

## Inventory

| Section | Subsection | Label (English) | Key | Extra keywords | New-feature / ApplyClassicDefault | File:line |
|---|---|---|---|---|---|---|
| General | Quick Actions | Run setup wizard | action button | first run, initial, getting started, import, tutorial, recommended beatmaps | - | Sec/General/QuickActionSettings.cs:42 |
| General | Quick Actions | Learn more about Ritsu | action button | - | - | Sec/General/QuickActionSettings.cs:49 |
| General | Quick Actions | Report an issue | action button | - | - | Sec/General/QuickActionSettings.cs:56 |
| General | Quick Actions | Export logs | action button | bug, report, logs, files | - | Sec/General/QuickActionSettings.cs:65 |
| General | Language | Language | game.CurrentLanguage (dropdown; not an OsuSetting) | - | - | Sec/General/LanguageSettings.cs:25 |
| General | Language | Prefer metadata in original language | FrameworkSetting.ShowUnicode | - | - | Sec/General/LanguageSettings.cs:31 |
| General | Language | Prefer 24-hour time display | OsuSetting.Prefer24HourTime | - | - | Sec/General/LanguageSettings.cs:36 |
| General | Updates (desktop, only when `UsesRitsuReleaseFeed`) | Automatically check for and download Ritsu updates | OsuSetting.RitsuAutomaticUpdates | - | - | Sec/General/UpdateSettings.cs:55 |
| General | Updates (desktop, only when not the Ritsu feed) | Release stream | OsuSetting.ReleaseStream | version | - | Sec/General/UpdateSettings.cs:63 |
| General | Updates | Check for updates | action button | - | - | Sec/General/UpdateSettings.cs:95 |
| General | Installation (desktop) | Open Ritsu folder | action button (storage.PresentExternally) | logs, files, access, directory | - | Sec/General/InstallationSettings.cs:27 |
| General | Installation (desktop) | Change folder location... | action button (opens MigrationSelectScreen, dangerous style) | - | - | Sec/General/InstallationSettings.cs:37 |
| Ritsu | Song Select | Use stable font (Aller) | OsuSetting.ToriiLegacyFont | font, aller, typeface, stable, legacy, song, select, torii | NewFeature LegacyFont (`ToriiSongSelectSettings.cs:35`) | Sec/Torii/ToriiSongSelectSettings.cs:31 |
| Ritsu | Song Select | Strictly vertical UI (no slant) | OsuSetting.UnslantedSongSelectUI (same key as User Interface > Song Select) | slant, unslant, vertical, straight, shear, song, select, torii | - | Sec/Torii/ToriiSongSelectSettings.cs:43 |
| Ritsu | Catalogues (only when `RitsuOffline.Enabled`) | Beatmap catalogue | RitsuCatalogueSources.Preference (dropdown RitsuCatalogueProvider) | mirror, downloads, torii, hinai | - | Sec/Torii/ToriiCatalogueSettings.cs:17 |
| Ritsu | Menus | Accent hue | OsuSetting.CustomUIAccentHue (slider) | - | - | Sec/Torii/ToriiMenusSettings.cs:39 |
| Ritsu | Menus | UI theme | OsuSetting.UITheme (UIThemeDropdownAndRestart; same control as Skin) | - | - | Sec/Torii/ToriiMenusSettings.cs:62 (caption in Settings/UIThemeDropdownAndRestart.cs:73) |
| Ritsu | Menus | Show NSFW profile media | bindable not read (hint says "Saved to your account") | nsfw, explicit, adult, profile, media, avatar, cover, 18 | NewFeature NsfwProfileMedia (`ToriiMenusSettings.cs:56`) | Sec/Torii/ToriiMenusSettings.cs:53 |
| Ritsu | Menus | Menu cursor style | OsuSetting.MenuCursorStyle (same key as User Interface > General) | cursor, gameplay, skin, torii, style | - | Sec/Torii/ToriiMenusSettings.cs:67 |
| Ritsu | Menus | Show server pulse on toolbar | OsuSetting.ToriiServerPulseEnabled (same key as Ritsu > Server) | pulse, toolbar, server, activity, online, live, torii, playing, heartbeat | - | Sec/Torii/ToriiMenusSettings.cs:77 |
| Ritsu | Menus | Auto-hide toolbar | OsuSetting.ToriiAutoHideToolbar | toolbar, taskbar, navbar, auto, hide, reveal, hover, immersive, torii | NewFeature AutoHideToolbar (`:88`) | Sec/Torii/ToriiMenusSettings.cs:85 |
| Ritsu | Menus | Custom UI hue | OsuSetting.CustomUIHueEnabled | hue, colour, color, accent, tint, theme | - | Sec/Torii/ToriiMenusSettings.cs:95 |
| Ritsu | Menus | UI hue | OsuSetting.CustomUIHue (hue picker) | hue, colour, color, tint | - | Sec/Torii/ToriiMenusSettings.cs:104 |
| Ritsu | Menus | Separate accent hue | OsuSetting.CustomUIAccentEnabled (bound at `:36`) | accent, hue, highlight, hover | - | Sec/Torii/ToriiMenusSettings.cs:113 |
| Ritsu | Menus | (accent hue picker, no caption) | not read | accent, hue, highlight | - | Sec/Torii/ToriiMenusSettings.cs:120 |
| Ritsu | Graphics | Potato mode (extreme performance) | OsuSetting.ToriiPotatoMode (restart prompt) | - | - | Sec/Torii/ToriiGraphicsSettings.cs:25; caption Settings/PotatoModeToggleAndRestart.cs:44 |
| Ritsu | Graphics | Input/audio thread rate | OsuSetting.ToriiInputAudioHz (same key as Graphics > Renderer) | hz, polling, rate, input, audio, thread, latency, 8000, performance | NewFeature InputAudioHz (`:31`) | Sec/Torii/ToriiGraphicsSettings.cs:28 |
| Ritsu | Gameplay | Local profile playtime method | OsuSetting.RitsuPlaytimeMode (dropdown) | - | - | Sec/Torii/ToriiGameplaySettings.cs:31 |
| Ritsu | Gameplay | Confirm Retry/Quit on long attempts | OsuSetting.ToriiConfirmDangerousButtonsOnLongAttempts | retry, quit, confirm, pause, fail, double, click, misclick, torii | NewFeature ConfirmDangerousButtons (`:40`) | Sec/Torii/ToriiGameplaySettings.cs:37 |
| Ritsu | Gameplay | Constant hitsound volume | OsuSetting.ToriiConstantHitsoundVolume | hitsound, hitsounds, volume, constant, quiet, silent, mcosu, torii | NewFeature ConstantHitsoundVolume (`:50`) | Sec/Torii/ToriiGameplaySettings.cs:47 |
| Ritsu | Gameplay | Skip breaks mid-map | OsuSetting.ToriiSkipBreaksEnabled | skip, break, breaks, mid, map, fast, forward, torii | NewFeature SkipBreaks (`:60`) | Sec/Torii/ToriiGameplaySettings.cs:57 |
| Ritsu | Gameplay | Skip breaks with a single confirmation | OsuSetting.ToriiSkipBreaksSingleConfirmation | skip, break, breaks, single, confirmation, double, press, misclick, torii | NewFeature SkipBreaksSingleConfirmation (`:70`) | Sec/Torii/ToriiGameplaySettings.cs:67 |
| Ritsu | Gameplay | Skip directly to the end of breaks | OsuSetting.RitsuSkipBreakToEnd | - | - | Sec/Torii/ToriiGameplaySettings.cs:77 |
| Ritsu | Key debounce (mirror of Input > Key debounce) | Filter double-taps (rapid trigger / chatter) | OsuSetting.ToriiKeyDebounceEnabled | debounce, chatter, unchatter, double, tap, rapid, trigger, switch, bounce, torii | NewFeature KeyDebounce (`Input/KeyDebounceSettings.cs:34`) | Sec/Input/KeyDebounceSettings.cs:29 |
| Ritsu | Key debounce (mirror of Input > Key debounce) | Threshold (ms) | OsuSetting.ToriiKeyDebounceThresholdMs | debounce, chatter, threshold, ms, milliseconds | - | Sec/Input/KeyDebounceSettings.cs:41 |
| Ritsu | User Aura (only when not offline) | Show user auras | OsuSetting.UserAuraEnabled | aura, particles, torii, title, effect | - | Sec/Torii/ToriiAuraSettings.cs:65 |
| Ritsu | User Aura (only when not offline) | My equipped aura | dropdown (selectedOption; key not read) | aura, title, torii, cosmetic, equip | - | Sec/Torii/ToriiAuraSettings.cs:76 |
| Ritsu | Server (only when not offline) | Show server pulse on toolbar | OsuSetting.ToriiServerPulseEnabled (same key as Ritsu > Menus) | pulse, server, activity, online, toolbar, playing, torii | - | Sec/Torii/ToriiServerSettings.cs:33 |
| Ritsu | Briefing (only when not offline) | Generate new briefing | action button | torii, briefing, refresh, generate, daily | - | Sec/Torii/ToriiBriefingSettings.cs:26 |
| Ritsu | Briefing (only when not offline) | Show again last briefing | action button | torii, briefing, last, reopen, history, again | - | Sec/Torii/ToriiBriefingSettings.cs:33 |
| Ritsu | Briefing (only when not offline) | Replay last recalc | action button | torii, briefing, recalc, replay, mass, pp-dev, gains, losses | - | Sec/Torii/ToriiBriefingSettings.cs:40 |
| Ritsu | Data source | Manage Ritsu data source | action button (opens ToriiLazerDataSelectScreen) | torii, lazer, storage, folder, maps, skins, scores, portable, data | - | Sec/Torii/ToriiStorageSettings.cs:26 |
| Ritsu | Taiko (mirror of the taiko ruleset) | Rate-adjusted hit animations | TaikoRulesetSetting.RateAdjustedHitAnimation (same key as ruleset taiko) | taiko, hit, animation, celebrate, stable, vanish | - | Rulesets.Taiko/ToriiTaikoSettings.cs:41 |
| Ritsu | Android (Android only) | Low-latency audio (Oboe) | OsuSetting.EnableOboeAudio | oboe, android, latency, aaudio, mmap, low latency, audio | NewFeature OboeAudio (`:41`) | Sec/Torii/ToriiAndroidSettings.cs:32 |
| Skin | (section body, no subsection) | Current skin | skins.CurrentSkinInfo (dropdown; not an OsuSetting) | skins (filter term) | - | Sec/SkinSection.cs:70 |
| Skin | (section body) | Rename | action button (rename popover) | - | - | Sec/SkinSection.cs:82 |
| Skin | (section body) | Export | action button | - | - | Sec/SkinSection.cs:83 |
| Skin | (section body) | Delete | action button (dangerous) | - | - | Sec/SkinSection.cs:84 |
| Skin | (section body) | Pin / Unpin (favourite) | action button (pin list in a JSON sidecar, not Realm) | - | - | Sec/SkinSection.cs:87 (text set at :242) |
| Skin | (section body) | Show hit circle numbers | OsuSetting.ShowHitCircleNumbers | skin, numbers, circles, slider heads | - | Sec/SkinSection.cs:90 |
| Skin | (section body) | Skin layout editor | action button (toggles skin editor) | - | - | Sec/SkinSection.cs:98 |
| Skin | (section body) | Skin Workshop | action button (pushes SkinWorkshopScreen; hard-coded text, Ritsu-specific) | - | - | Sec/SkinSection.cs:104 |
| Skin | (section body) | Cycle through favourites only | OsuSetting.CycleSkinsThroughFavoritesOnly | skin, cycle, favourite, favorite, pin, hotkey, keybind | - | Sec/SkinSection.cs:109 |
| Skin | (section body) | UI theme | OsuSetting.UITheme (same control as Ritsu > Menus) | - | - | Sec/SkinSection.cs:118 (caption Settings/UIThemeDropdownAndRestart.cs:73) |
| Input | Keyboard bindings | Configure (button; opens key binding panel) | action button | - | - | Sec/Input/BindingSettings.cs:24 |
| Input | Key debounce (anti-chatter) | Filter double-taps (rapid trigger / chatter) | OsuSetting.ToriiKeyDebounceEnabled (same key as Ritsu mirror) | debounce, chatter, unchatter, double, tap, rapid, trigger, switch, bounce, torii | NewFeature KeyDebounce (`:34`) | Sec/Input/KeyDebounceSettings.cs:29 |
| Input | Key debounce (anti-chatter) | Threshold (ms) | OsuSetting.ToriiKeyDebounceThresholdMs (same key as Ritsu mirror) | debounce, chatter, threshold, ms, milliseconds | - | Sec/Input/KeyDebounceSettings.cs:41 |
| Input | Mouse (handler subsection) | High precision mouse | relative mode bindable (key not read) | raw, input, relative, cursor, sensitivity, speed, velocity | - | Sec/Input/MouseSettings.cs:58 |
| Input | Mouse | Cursor sensitivity | slider bindable (key not read) | speed, velocity | - | Sec/Input/MouseSettings.cs:68 |
| Input | Mouse | Confine mouse cursor to window | OsuSetting.ConfineMouseMode (hint changes in fullscreen, `:145-150`) | - | - | Sec/Input/MouseSettings.cs:81 |
| Input | Mouse | Disable mouse wheel adjusting volume during gameplay | OsuSetting.MouseDisableWheel | - | - | Sec/Input/MouseSettings.cs:86 |
| Input | Mouse | Disable clicks during gameplay | OsuSetting.MouseDisableButtons | - | - | Sec/Input/MouseSettings.cs:92 |
| Input | Joystick / Gamepad (handler subsection) | Deadzone | slider bindable localDeadzone (key not read) | - | - | Sec/Input/JoystickSettings.cs:43 |
| Input | Pen / Tablet (External) (handler subsection) | Pen sensitivity | slider bindable handlerSensitivity (key not read) | speed, velocity | - | Sec/Input/PenSettings.cs:37 |
| Input | Tablet (desktop, `ITabletHandler`) | Reset to full area | action button | - | - | Sec/Input/TabletSettings.cs:114 |
| Input | Tablet | Conform to current game aspect ratio | action button | - | - | Sec/Input/TabletSettings.cs:125 |
| Input | Tablet | X Offset | slider offsetX (key not read) | - | - | Sec/Input/TabletSettings.cs:143 |
| Input | Tablet | Y Offset | slider offsetY (key not read) | - | - | Sec/Input/TabletSettings.cs:150 |
| Input | Tablet | Rotation (slider + preset buttons, `RotationPresetButtons.cs:66-71`) | slider rotation (key not read) | - | - | Sec/Input/TabletSettings.cs:157 |
| Input | Tablet | Aspect Ratio | slider aspectRatio (key not read) | - | - | Sec/Input/TabletSettings.cs:168 |
| Input | Tablet | Lock aspect ratio | checkbox aspectLock (key not read) | - | - | Sec/Input/TabletSettings.cs:173 |
| Input | Tablet | Width | slider sizeX (key not read) | - | - | Sec/Input/TabletSettings.cs:179 |
| Input | Tablet | Height | slider sizeY (key not read) | - | - | Sec/Input/TabletSettings.cs:186 |
| Input | Tablet | Tip pressure for click | slider pressureThreshold (key not read) | - | - | Sec/Input/TabletSettings.cs:193 |
| Input | Touch (handler subsection) | Disable taps during gameplay | OsuSetting.TouchDisableGameplayTaps | - | - | Sec/Input/TouchSettings.cs:35 |
| User Interface | Appearance | Interface set (dropdown; Lazer, Stable, g0v0, or workshop sets) | not read | stable, legacy, results, footer, song select, interface, set | - | Sec/UserInterface/InterfaceSetSettings.cs:26 |
| User Interface | General | Rotate cursor when dragging | OsuSetting.CursorRotation | spin | - | Sec/UserInterface/GeneralSettings.cs:25 |
| User Interface | General | Menu cursor size | OsuSetting.MenuCursorSize | - | - | Sec/UserInterface/GeneralSettings.cs:33 |
| User Interface | General | Menu cursor style | OsuSetting.MenuCursorStyle (same key as Ritsu > Menus) | cursor, gameplay, skin, torii | - | Sec/UserInterface/GeneralSettings.cs:55 |
| User Interface | General | Skin interfaces override the current interface when they exist | OsuSetting.RitsuSkinInterfacesOverride | skin, hud, layout, interface, workshop | - | Sec/UserInterface/GeneralSettings.cs:63 |
| User Interface | General | Parallax | OsuSetting.MenuParallaxScale | - | - | Sec/UserInterface/GeneralSettings.cs:71 |
| User Interface | General | Hold-to-confirm activation time | OsuSetting.UIHoldActivationDelay | delay | ApplyClassicDefault (`:85`) | Sec/UserInterface/GeneralSettings.cs:78 |
| User Interface | Main Menu | Menu tips | OsuSetting.MenuTips | - | - | Sec/UserInterface/MainMenuSettings.cs:33 |
| User Interface | Main Menu | Interface voices | OsuSetting.MenuVoice | intro, welcome | - | Sec/UserInterface/MainMenuSettings.cs:38 |
| User Interface | Main Menu | g0v0! music theme | OsuSetting.MenuMusic | intro, welcome | - | Sec/UserInterface/MainMenuSettings.cs:46 |
| User Interface | Main Menu | Intro sequence | OsuSetting.IntroSequence (dropdown) | - | - | Sec/UserInterface/MainMenuSettings.cs:54 |
| User Interface | Main Menu | Background source | OsuSetting.MenuBackgroundSource (dropdown) | - | - | Sec/UserInterface/MainMenuSettings.cs:59 |
| User Interface | Main Menu | Seasonal backgrounds | OsuSetting.SeasonalBackgroundMode (dropdown) | - | - | Sec/UserInterface/MainMenuSettings.cs:67 |
| User Interface | Song Select | Show converted beatmaps | OsuSetting.ShowConvertedBeatmaps | converts, converted | - | Sec/UserInterface/SongSelectSettings.cs:26 |
| User Interface | Song Select | Random selection algorithm | OsuSetting.RandomSelectAlgorithm (dropdown) | - | - | Sec/UserInterface/SongSelectSettings.cs:34 |
| User Interface | Song Select | Mod select hotkey style | OsuSetting.ModSelectHotkeyStyle (dropdown) | - | ApplyClassicDefault (`:43`) | Sec/UserInterface/SongSelectSettings.cs:39 |
| User Interface | Song Select | Automatically focus search text box in mod select | OsuSetting.ModSelectTextSearchStartsActive | - | ApplyClassicDefault (`:51`) | Sec/UserInterface/SongSelectSettings.cs:47 |
| User Interface | Song Select | Background blur (label from Gameplay strings) | OsuSetting.SongSelectBackgroundBlur | - | - | Sec/UserInterface/SongSelectSettings.cs:55 |
| User Interface | Song Select | Strictly vertical UI (no slant) | OsuSetting.UnslantedSongSelectUI (same key as Ritsu > Song Select) | slant, slanted, shear, vertical, rectangular, diagonal | - | Sec/UserInterface/SongSelectSettings.cs:65 |
| Gameplay | General | Score display mode | OsuSetting.ScoreDisplayMode (dropdown) | scoring | ApplyClassicDefault (`:31`) | Sec/Gameplay/GeneralSettings.cs:26 |
| Gameplay | General | Hit lighting (label from Graphics strings) | OsuSetting.HitLighting | - | - | Sec/Gameplay/GeneralSettings.cs:35 |
| Gameplay | General | Star fountains | OsuSetting.StarFountains | - | - | Sec/Gameplay/GeneralSettings.cs:40 |
| Gameplay | Audio | Hitsound stereo separation | OsuSetting.PositionalHitsoundsLevel (slider) | positional, balance | - | Sec/Gameplay/AudioSettings.cs:25 |
| Gameplay | Audio | Always play first combo break sound | OsuSetting.AlwaysPlayFirstComboBreak | - | ApplyClassicDefault (`:40`) | Sec/Gameplay/AudioSettings.cs:36 |
| Gameplay | Background | Background dim | OsuSetting.DimLevel (slider) | - | - | Sec/Gameplay/BackgroundSettings.cs:24 |
| Gameplay | Background | Background blur | OsuSetting.BlurLevel (slider) | - | - | Sec/Gameplay/BackgroundSettings.cs:31 |
| Gameplay | Background | Lighten playfield during breaks | OsuSetting.LightenDuringBreaks | dim, level | - | Sec/Gameplay/BackgroundSettings.cs:38 |
| Gameplay | Background | Fade playfield to red when health is low | OsuSetting.FadePlayfieldWhenHealthLow | - | - | Sec/Gameplay/BackgroundSettings.cs:46 |
| Gameplay | Beatmap | Beatmap skins | OsuSetting.BeatmapSkins | - | - | Sec/Gameplay/BeatmapSettings.cs:29 |
| Gameplay | Beatmap | Beatmap colours | OsuSetting.BeatmapColours | combo, override, color | - | Sec/Gameplay/BeatmapSettings.cs:34 |
| Gameplay | Beatmap | Beatmap hitsounds | OsuSetting.BeatmapHitsounds | samples, override | - | Sec/Gameplay/BeatmapSettings.cs:42 |
| Gameplay | Beatmap | Storyboard / video (label from Graphics strings) | OsuSetting.ShowStoryboard | - | - | Sec/Gameplay/BeatmapSettings.cs:50 |
| Gameplay | Beatmap | Combo colour normalisation (label from Graphics strings) | bindable comboColourNormalisation (key not read) | color | - | Sec/Gameplay/BeatmapSettings.cs:55 |
| Gameplay | HUD | HUD overlay visibility mode | OsuSetting.HUDVisibilityMode (dropdown) | - | - | Sec/Gameplay/HUDSettings.cs:24 |
| Gameplay | HUD | Show replay settings overlay | OsuSetting.ReplaySettingsOverlay | hide | - | Sec/Gameplay/HUDSettings.cs:30 |
| Gameplay | HUD | Always show key overlay | OsuSetting.KeyOverlay | counter | - | Sec/Gameplay/HUDSettings.cs:38 |
| Gameplay | HUD | Always show gameplay leaderboard | OsuSetting.GameplayLeaderboard | - | - | Sec/Gameplay/HUDSettings.cs:46 |
| Gameplay | HUD | Require holding key to pause gameplay | OsuSetting.AlwaysRequireHoldingForPause | - | - | Sec/Gameplay/HUDSettings.cs:51 |
| Gameplay | HUD | Always show hold for menu button | OsuSetting.AlwaysShowHoldForMenuButton | - | - | Sec/Gameplay/HUDSettings.cs:56 |
| Gameplay | HUD | Show health display even when you can't fail | OsuSetting.ShowHealthDisplayWhenCantFail | hp, bar | ApplyClassicDefault (`:66`) | Sec/Gameplay/HUDSettings.cs:61 |
| Gameplay | Input | Gameplay cursor size (label from Skin strings) | OsuSetting.GameplayCursorSize (slider) | - | - | Sec/Gameplay/InputSettings.cs:25 |
| Gameplay | Input | Adjust gameplay cursor size based on current beatmap | OsuSetting.AutoCursorSize | - | - | Sec/Gameplay/InputSettings.cs:32 |
| Gameplay | Input | Show gameplay cursor during touch input | OsuSetting.GameplayCursorDuringTouch | touchscreen | - | Sec/Gameplay/InputSettings.cs:37 |
| Gameplay | Input (Windows only, `:45`) | Disable Windows key during gameplay | OsuSetting.GameplayDisableWinKey | - | - | Sec/Gameplay/InputSettings.cs:49 |
| Gameplay | Mods | Show difficulty statistics in mod selection | OsuSetting.ShowModDifficultyAttributes | - | - | Sec/Gameplay/ModsSettings.cs:27 |
| Gameplay | Mods | Increase first object visibility on visual impairment mods | OsuSetting.IncreaseFirstObjectVisibility | approach, circle, hidden | - | Sec/Gameplay/ModsSettings.cs:32 |
| Audio | Devices | Output device | audio.AudioDevice (dropdown; not an OsuSetting) | speaker, headphone, output | - | Sec/Audio/AudioDevicesSettings.cs:40 |
| Audio | Devices (Windows only, `:47`) | Use legacy audio mode | legacy audio checkbox (key not read) | wasapi, latency, exclusive, legacy, experimental | - | Sec/Audio/AudioDevicesSettings.cs:236 (checkbox also `:49`) |
| Audio | Devices (Windows only, `:47`) | Exclusive audio device access | exclusive audio checkbox (key not read) | wasapi, latency, exclusive | NewFeature WasapiExclusive (`:144`) | Sec/Audio/AudioDevicesSettings.cs:142 |
| Audio | Volume | Master | audio.Volume (AudioManager bindable; key not read) | - | - | Sec/Audio/VolumeSettings.cs:25 |
| Audio | Volume | Master (window inactive) | OsuSetting.VolumeInactive | - | - | Sec/Audio/VolumeSettings.cs:33 |
| Audio | Volume | Music | audio.VolumeTrack (AudioManager bindable; key not read) | - | - | Sec/Audio/VolumeSettings.cs:40 |
| Audio | Volume | Effect | audio.VolumeSample (AudioManager bindable; key not read) | - | - | Sec/Audio/VolumeSettings.cs:48 |
| Audio | Volume | Hitsound | OsuSetting.HitsoundVolume | - | - | Sec/Audio/VolumeSettings.cs:56 |
| Audio | Offset | Audio offset (slider with suggested-offset note) | OsuSetting.AudioOffset | - | - | Sec/Audio/OffsetSettings.cs:28; slider caption Sec/Audio/AudioOffsetAdjustControl.cs:61 |
| Audio | Offset | Apply suggested offset (button) | action button | - | - | Sec/Audio/AudioOffsetAdjustControl.cs:93 |
| Audio | Offset | Adjust beatmap offset automatically | OsuSetting.AutomaticallyAdjustBeatmapOffset | - | - | Sec/Audio/OffsetSettings.cs:33 |
| Graphics | Layout | Screen mode | FrameworkSetting.WindowMode (dropdown) | - | - | Sec/Graphics/LayoutSettings.cs:108 |
| Graphics | Layout | Display | not read (display dropdown, currentDisplay) | - | - | Sec/Graphics/LayoutSettings.cs:118 |
| Graphics | Layout | Resolution (fullscreen) | FrameworkSetting.SizeFullscreen | - | - | Sec/Graphics/LayoutSettings.cs:127 |
| Graphics | Layout | Resolution (windowed) | FrameworkSetting.WindowedSize (windowedResolution) | - | - | Sec/Graphics/LayoutSettings.cs:137 |
| Graphics | Layout | Minimise Ritsu when switching to another app | FrameworkSetting.MinimiseOnFocusLossInFullscreen (shown only desktop + fullscreen, `:368`) | alt-tab, minimize, focus, hide | - | Sec/Graphics/LayoutSettings.cs:147 |
| Graphics | Layout | Shrink game to avoid cameras and notches | OsuSetting.SafeAreaConsiderations | - | - | Sec/Graphics/LayoutSettings.cs:156 |
| Graphics | Layout | UI scaling | OsuSetting.UIScale (slider) | scale, letterbox | - | Sec/Graphics/LayoutSettings.cs:164 |
| Graphics | Layout | Screen scaling | OsuSetting.Scaling (dropdown) | scale, letterbox | - | Sec/Graphics/LayoutSettings.cs:175 |
| Graphics | Layout (scaling group, hidden when Scaling is Off, `:332`) | Horizontal position | OsuSetting.ScalingPositionX | screen, scaling | - | Sec/Graphics/LayoutSettings.cs:192 |
| Graphics | Layout (scaling group) | Vertical position | OsuSetting.ScalingPositionY | screen, scaling | - | Sec/Graphics/LayoutSettings.cs:202 |
| Graphics | Layout (scaling group) | Horizontal scale | OsuSetting.ScalingSizeX | screen, scaling | - | Sec/Graphics/LayoutSettings.cs:212 |
| Graphics | Layout (scaling group) | Vertical scale | OsuSetting.ScalingSizeY | screen, scaling | - | Sec/Graphics/LayoutSettings.cs:222 |
| Graphics | Layout (scaling group) | Background dim (label from Gameplay strings) | OsuSetting.ScalingBackgroundDim | - | - | Sec/Graphics/LayoutSettings.cs:232 |
| Graphics | Renderer | Renderer | FrameworkSetting.Renderer (dropdown) | compatibility, directx | - | Sec/Graphics/RendererSettings.cs:56 |
| Graphics | Renderer | Frame limiter | FrameworkSetting.FrameSync | fps, framerate | - | Sec/Graphics/RendererSettings.cs:66 |
| Graphics | Renderer | Input/audio thread rate | OsuSetting.ToriiInputAudioHz (same key as Ritsu > Graphics) | hz, polling, rate, input, audio, thread, latency, 8000, performance | - | Sec/Graphics/RendererSettings.cs:76 |
| Graphics | Renderer | I am stupid, I ignore warnings and want no limits | FrameworkSetting.AllowDangerousUnlimitedNoCap | fps, unlimited, no cap, danger, audio | - | Sec/Graphics/RendererSettings.cs:85 |
| Graphics | Renderer | Threading mode | FrameworkSetting.ExecutionMode (dropdown) | - | - | Sec/Graphics/RendererSettings.cs:95 |
| Graphics | Renderer | Show FPS | OsuSetting.ShowFpsDisplay | framerate, counter | - | Sec/Graphics/RendererSettings.cs:100 |
| Graphics | Renderer | Show latency counter v2 | OsuSetting.ToriiPerformanceCounter | framerate, counter, latency, performance, audio, input | NewFeature LatencyCounter (`:113`) | Sec/Graphics/RendererSettings.cs:110 |
| Graphics | Renderer (non-Windows/Android/iOS only, `:126`) | Force SDL3 backend | OsuSetting.ForceSDL3 | sdl, sdl2, sdl3, backend, linux, macos, window, input | - | Sec/Graphics/RendererSettings.cs:137 |
| Graphics | Screenshots | Screenshot format | OsuSetting.ScreenshotFormat (dropdown) | - | - | Sec/Graphics/ScreenshotSettings.cs:25 |
| Graphics | Screenshots | Show menu cursor in screenshots | OsuSetting.ScreenshotCaptureMenuCursor | - | - | Sec/Graphics/ScreenshotSettings.cs:30 |
| Graphics | Video Playback | Use hardware acceleration | FrameworkSetting.HardwareVideoDecoder | - | - | Sec/Graphics/VideoSettings.cs:33 |
| Online (hidden when offline) | Content downloads | Warn before opening external links | OsuSetting.ExternalLinkWarning | - | - | Sec/Online/ContentDownloadSettings.cs:24 |
| Online | Content downloads | Prefer downloads without video | OsuSetting.PreferNoVideo | no-video | - | Sec/Online/ContentDownloadSettings.cs:29 |
| Online | Content downloads | Automatically download missing beatmaps | OsuSetting.AutomaticallyDownloadMissingBeatmaps | spectator, replay | - | Sec/Online/ContentDownloadSettings.cs:37 |
| Online | Content downloads | Show explicit content in search results | OsuSetting.ShowOnlineExplicitContent | nsfw, 18+, offensive | - | Sec/Online/ContentDownloadSettings.cs:45 |
| Online | Content downloads | Hide all country flags | OsuSetting.HideCountryFlags | - | - | Sec/Online/ContentDownloadSettings.cs:53 |
| Online | Alerts and Privacy | Show a notification when someone mentions your name | OsuSetting.NotifyOnUsernameMentioned | - | - | Sec/Online/AlertsAndPrivacySettings.cs:30 |
| Online | Alerts and Privacy | Show a notification when you receive a private message | OsuSetting.NotifyOnPrivateMessage | - | - | Sec/Online/AlertsAndPrivacySettings.cs:35 |
| Online | Alerts and Privacy | Show notification popups when friends change status | OsuSetting.NotifyOnFriendPresenceChange | - | - | Sec/Online/AlertsAndPrivacySettings.cs:40 |
| Online | Alerts and Privacy | Private messages from friends only (AccountsStrings.PrivacyFriendsOnly; English text not resolved, see below) | OsuSetting.PMFriendsOnly | - | - | Sec/Online/AlertsAndPrivacySettings.cs:46 |
| Online | Integrations (desktop only) | Discord Rich Presence | OsuSetting.DiscordRichPresence (dropdown) | - | - | Sec/Online/IntegrationSettings.cs:24 |
| Ritsu local profiles | Local profiles (patch 2, `LocalProfileBehaviourSettings`) | Import replays from a folder (dynamic text, e.g. "Import replays from a folder. Needs local profile.") | action button | osr, replay, import, folder | - | LocalPriority/LocalPrioritySection.cs:254 (text :180) |
| Ritsu local profiles | Local profiles | Export top N replays of the active profile to a folder (N = LocalProfileManager.TOP_REPLAYS_EXPORT_COUNT, value not read; dynamic text) | action button | osr, replay, export, folder, top, best | - | LocalPriority/LocalPrioritySection.cs:263 (text :178) |
| Ritsu local profiles | Local profiles | Export all replays of the active profile to a folder (dynamic text) | action button | osr, replay, export, folder, all | - | LocalPriority/LocalPrioritySection.cs:272 (text :179) |
| Ritsu local profiles | Local profiles | Rebuild play statistics from saved scores (every profile) | action button | statistics, stats, rebuild, recalculate, repair, replay, play count, history | - | LocalPriority/LocalPrioritySection.cs:283 |
| Ritsu local profiles | Local profiles | Reset SD/PF/SP profile count (dynamic enable) | action button | sudden, death, perfect, speedrun, sd, pf, sp, count, number, reset | - | LocalPriority/LocalPrioritySection.cs:289 (text :164) |
| Ritsu local profiles | Local profiles | Remove scores for beatmaps that can't be calculated | action button (dangerous) | difficulty, broken, error, calculate, pp | - | LocalPriority/LocalPrioritySection.cs:301 |
| Ritsu local profiles | Local profiles | Remove every play dated before the year 2000 | action button (dangerous) | date, 0001, history, broken, emergency | - | LocalPriority/LocalPrioritySection.cs:307 |
| Ritsu local profiles | Local profiles | Delete profiles without asking. Keeps their scores | LocalProfileManager bindable DeleteKeepingScoresWithoutAsking (not OsuSetting) | - | - | LocalPriority/LocalPrioritySection.cs:313 |
| Ritsu local profiles | Local profiles | Delete profiles without asking WITH their scores | LocalProfileManager bindable DeleteWithScoresWithoutAsking | - | - | LocalPriority/LocalPrioritySection.cs:318 |
| Ritsu local profiles | Local profiles | Extend SD/PF death timer to 1 minute | LocalProfileManager bindable LongerLastLook | - | - | LocalPriority/LocalPrioritySection.cs:323 |
| Ritsu local profiles | Local profiles | Suggest syncing plays saved under the same name | LocalProfileManager bindable SuggestSyncingSameNamePlays | - | - | LocalPriority/LocalPrioritySection.cs:329 |
| Ritsu local profiles | Local profiles | Create profiles with mod rules | LocalProfileManager bindable ProfilesWithModRules | - | - | LocalPriority/LocalPrioritySection.cs:335 |
| Ritsu local profiles | Local profiles | Notify when switching profiles automatically | LocalProfileManager bindable AutoSwitchNotifications | - | - | LocalPriority/LocalPrioritySection.cs:341 |
| Ritsu local profiles | Local profiles | Switch profiles on beatmap start if rules are true | LocalProfileManager bindable SwitchOnBeatmapStart | - | - | LocalPriority/LocalPrioritySection.cs:346 |
| Ritsu local profiles | Local profiles | Show total hit accuracy | LocalProfileManager bindable ShowTotalAccuracy | - | - | LocalPriority/LocalPrioritySection.cs:351 |
| Ritsu local profiles | Local profiles | Count every map and play as ranked | LocalProfileManager bindable CountEverythingAsRanked | - | - | LocalPriority/LocalPrioritySection.cs:357 |
| Ritsu local profiles | Local profiles | Count LOCAL maps towards PP | LocalProfileManager bindable LocalMapsGivePerformance | - | - | LocalPriority/LocalPrioritySection.cs:362 |
| Ritsu local profiles | Local profiles | Gray out scores that do not go towards PP rather instead of hiding | LocalProfileManager bindable ShowNonCountingScores | - | - | LocalPriority/LocalPrioritySection.cs:368 |
| Ritsu local profiles | Profile Colors (group) | Color profile pages | LocalProfileManager bindable ProfileColouring | colour, color, hue, tint, theme, supporter, rgb | - | LocalPriority/LocalPrioritySection.cs:407 |
| Ritsu local profiles | Profile Colors (group) | (colour picker, no caption; shown when colouring is on) | LocalProfileManager bindable ProfileColour | - | - | LocalPriority/LocalPrioritySection.cs:419 |
| Maintenance | General | Import files | action button | - | - | Sec/Maintenance/GeneralSettings.cs:34 |
| Maintenance | General | Run latency certifier | action button | - | - | Sec/Maintenance/GeneralSettings.cs:45 |
| Maintenance | Beatmaps | Delete ALL beatmaps | action button (dangerous) | - | - | Sec/Maintenance/BeatmapSettings.cs:28 |
| Maintenance | Beatmaps | Delete ALL beatmap videos | action button (dangerous) | - | - | Sec/Maintenance/BeatmapSettings.cs:41 |
| Maintenance | Beatmaps | Reset ALL beatmap offsets | action button (dangerous) | - | - | Sec/Maintenance/BeatmapSettings.cs:54 |
| Maintenance | Beatmaps | Restore all hidden difficulties (block condition at `:68` not read) | action button | - | - | Sec/Maintenance/BeatmapSettings.cs:69 |
| Maintenance | Beatmaps | Restore all recently deleted beatmaps | action button | - | - | Sec/Maintenance/BeatmapSettings.cs:78 |
| Maintenance | Skins | Delete ALL skins | action button (dangerous) | - | - | Sec/Maintenance/SkinSettings.cs:23 |
| Maintenance | Collections | Delete ALL collections | action button (dangerous) | - | - | Sec/Maintenance/CollectionsSettings.cs:29 |
| Maintenance | Max PP | Precalculate full Max PP grid / Stop Max PP precalculation / Resume Max PP precalculation (dynamic) | action button (warmup.StopOrStartFull) | Max PP, worker, process, priority, smoothness (also the three label strings) | - | Sec/Maintenance/PerfectPerformanceSettings.cs:29 (keywords :30) |
| Maintenance | Max PP | Precalculation priority | OsuSetting.RitsuPerformanceWorkerPriority (dropdown) | Max PP, worker, process, priority, smoothness | - | Sec/Maintenance/PerfectPerformanceSettings.cs:56 |
| Maintenance | Scores | Delete ALL scores | action button (dangerous) | - | - | Sec/Maintenance/ScoreSettings.cs:23 |
| Maintenance | Mod presets | Import mod presets from JSON | action button | - | - | Sec/Maintenance/ModPresetSettings.cs:54 |
| Maintenance | Mod presets | Export mod presets to JSON | action button | - | - | Sec/Maintenance/ModPresetSettings.cs:63 |
| Maintenance | Mod presets | Delete ALL mod presets | action button (dangerous) | - | - | Sec/Maintenance/ModPresetSettings.cs:68 |
| Maintenance | Mod presets | Restore all recently deleted mod presets | action button | - | - | Sec/Maintenance/ModPresetSettings.cs:80 |
| Maintenance | Exclusive audio (last in section, hardware workaround per source comment) | Device period (hint at `:52`) | OsuSetting.ToriiExclusiveAudioPeriod (dropdown) | - | NewFeature ExclusiveAudioPeriod (`:62`) | Sec/Maintenance/ExclusiveAudioSettings.cs:51 |
| Debug | General (debug build only, `DebugSection.cs:24`) | Show log overlay | FrameworkSetting.ShowLogOverlay | - | - | Sec/DebugSettings/GeneralSettings.cs:20 |
| Debug | General (debug build only) | Bypass front-to-back render pass | DebugSetting.BypassFrontToBackPass | - | - | Sec/DebugSettings/GeneralSettings.cs:26 |
| Debug | Batch Import (debug build only) | Import beatmaps from stable | action button | - | - | Sec/DebugSettings/BatchImportSettings.cs:29 |
| Debug | Batch Import (debug build only) | Import skins from stable | action button | - | - | Sec/DebugSettings/BatchImportSettings.cs:38 |
| Debug | Batch Import (debug build only) | Import collections from stable | action button | - | - | Sec/DebugSettings/BatchImportSettings.cs:47 |
| Debug | Batch Import (debug build only) | Import scores from stable | action button | - | - | Sec/DebugSettings/BatchImportSettings.cs:56 |
| Debug | Memory | Clear all caches | action button | - | - | Sec/DebugSettings/MemorySettings.cs:32 |
| Debug | Memory | GC mode | GCLatencyMode dropdown (key not read) | - | - | Sec/DebugSettings/MemorySettings.cs:45 |
| Debug | Memory (debug build only, block from `:65`) | Compact realm | action button | - | - | Sec/DebugSettings/MemorySettings.cs:71 |
| Debug | Memory (debug build only) | Block realm | action button | - | - | Sec/DebugSettings/MemorySettings.cs:89 |
| Debug | Memory (debug build only) | Unblock realm | action button | - | - | Sec/DebugSettings/MemorySettings.cs:93 |
| Debug | Frame profiler | Capture N s (N = RitsuFrameProfiler.CAPTURE_SECONDS) | action button | keywords variable (`:37`) | - | Sec/DebugSettings/ProfilerSettings.cs:36 |
| Debug | Frame profiler | Start continuous recording / Stop continuous recording (toggle) | action button | keywords variable (`:43`) | - | Sec/DebugSettings/ProfilerSettings.cs:42 (text :86) |
| Debug | Frame profiler | Open profiles folder | action button | keywords variable (`:49`) | - | Sec/DebugSettings/ProfilerSettings.cs:48 |
| Debug | Max PP | Clear Max PP cache (confirmation dialog) | action button | Max PP, wipe, reset, precalculation, benchmark | - | Sec/DebugSettings/PerfectPerformanceCacheSettings.cs:33 |
| Debug | Interface inspector | Open interface inspector (Ctrl+F1) | action button | draw visualiser, inspector, drawables, hierarchy, bounds, hidden | - | Sec/DebugSettings/InterfaceInspectorSettings.cs:25 |
| osu! ruleset | (ruleset subsection, `OsuSettingsSubsection`) | Snaking in sliders | OsuRulesetSetting.SnakingInSliders | - | - | Rulesets.Osu/UI/OsuSettingsSubsection.cs:32 |
| osu! ruleset | (ruleset subsection) | Snaking out sliders | OsuRulesetSetting.SnakingOutSliders | - | ApplyClassicDefault (`:41`) | Rulesets.Osu/UI/OsuSettingsSubsection.cs:37 |
| osu! ruleset | (ruleset subsection) | Hit animations | OsuRulesetSetting.HitAnimations | - | - | Rulesets.Osu/UI/OsuSettingsSubsection.cs:45 |
| osu! ruleset | (ruleset subsection) | Cursor trail | OsuRulesetSetting.ShowCursorTrail | - | - | Rulesets.Osu/UI/OsuSettingsSubsection.cs:51 |
| osu! ruleset | (ruleset subsection) | Cursor ripples | OsuRulesetSetting.ShowCursorRipples | - | - | Rulesets.Osu/UI/OsuSettingsSubsection.cs:56 |
| osu! ruleset | (ruleset subsection) | Playfield border style | OsuRulesetSetting.PlayfieldBorderStyle (dropdown) | - | - | Rulesets.Osu/UI/OsuSettingsSubsection.cs:61 |
| taiko ruleset | (ruleset subsection, `TaikoSettingsSubsection`) | Touch control scheme | TaikoRulesetSetting.TouchControlScheme (dropdown) | - | - | Rulesets.Taiko/TaikoSettingsSubsection.cs:34 |
| taiko ruleset | (ruleset subsection) | Hit animations | TaikoRulesetSetting.HitAnimations | - | - | Rulesets.Taiko/TaikoSettingsSubsection.cs:39 |
| taiko ruleset | (ruleset subsection) | Rate-adjusted hit animations | TaikoRulesetSetting.RateAdjustedHitAnimation (also mirrored in Ritsu > Taiko) | - | ApplyClassicDefault (`:50`) | Rulesets.Taiko/TaikoSettingsSubsection.cs:45 |
| mania ruleset | (ruleset subsection, `ManiaSettingsSubsection`) | Scrolling direction | ManiaRulesetSetting.ScrollDirection (dropdown) | - | - | Rulesets.Mania/ManiaSettingsSubsection.cs:34 |
| mania ruleset | (ruleset subsection) | Scroll speed | ManiaRulesetSetting.ScrollSpeed | - | - | Rulesets.Mania/ManiaSettingsSubsection.cs:39 |
| mania ruleset | (ruleset subsection) | Timing-based note colouring | ManiaRulesetSetting.TimingBasedNoteColouring | color | - | Rulesets.Mania/ManiaSettingsSubsection.cs:46 |
| mania ruleset | (ruleset subsection) | Touch overlay | ManiaRulesetSetting.TouchOverlay | - | - | Rulesets.Mania/ManiaSettingsSubsection.cs:56 |
| mania ruleset | (ruleset subsection, conditional block at `:61-62`, condition not read) | Mobile layout | ManiaRulesetSetting.MobileLayout (dropdown) | - | - | Rulesets.Mania/ManiaSettingsSubsection.cs:64 |

## Counts

Counts were taken from the table above (one row per control instance; mirrors counted in both places).

- Sections: 15 always-or-conditionally built from `SettingsOverlay.cs` (General, Ritsu, Skin, Input, User Interface, Gameplay, osu!, taiko, mania, Audio, Graphics, Online, Ritsu local profiles, Maintenance, Debug), plus AfToggleSection on 1 April only.
- Subsections: 62 (General 4, Ritsu 12, Skin 0 (section body), Input 7, User Interface 4, Gameplay 7, the three ruleset sections 1 each, Audio 3, Graphics 4, Online 3, Ritsu local profiles 1, Maintenance 8, Debug 6). Several are conditional on platform, debug build, Android or RitsuOffline (listed in the table).
- Controls: see the row count in the Counts note below.

Row count (data rows of the inventory table): 233 controls and actions, including the mirror rows (Ritsu > Key debounce, Ritsu > Taiko, Ritsu > Server and Menus pulse toggle, Graphics input/audio rate, Menu cursor style, Song Select no-slant, UI theme) and the debug-only and platform-only rows.

## Observations

Facts only. No grouping is proposed.

Same key shown in two places:

- `OsuSetting.ToriiInputAudioHz`: Graphics > Renderer (`Sec/Graphics/RendererSettings.cs:76`) and Ritsu > Graphics (`Sec/Torii/ToriiGraphicsSettings.cs:28`). Same label, "Input/audio thread rate". The two hints differ.
- `OsuSetting.ToriiServerPulseEnabled`: Ritsu > Menus (`Sec/Torii/ToriiMenusSettings.cs:77`) and Ritsu > Server (`Sec/Torii/ToriiServerSettings.cs:33`). Same label. Ritsu > Server is shown only when not offline.
- `OsuSetting.MenuCursorStyle`: User Interface > General (`Sec/UserInterface/GeneralSettings.cs:55`) and Ritsu > Menus (`Sec/Torii/ToriiMenusSettings.cs:67`). Same label.
- `OsuSetting.UnslantedSongSelectUI`: User Interface > Song Select (`Sec/UserInterface/SongSelectSettings.cs:65`) and Ritsu > Song Select (`Sec/Torii/ToriiSongSelectSettings.cs:43`). Same label.
- `OsuSetting.UITheme`: Skin (`Sec/SkinSection.cs:118`) and Ritsu > Menus (`Sec/Torii/ToriiMenusSettings.cs:62`). The same `UIThemeDropdownAndRestart` control is instantiated in both.
- `OsuSetting.ToriiKeyDebounceEnabled` and `OsuSetting.ToriiKeyDebounceThresholdMs`: Input > Key debounce and the Ritsu mirror (`Sec/ToriiSection.cs:40`, instance of `Sec/Input/KeyDebounceSettings.cs`). Same two controls, two instances.
- `RulesetSettings` taiko `RateAdjustedHitAnimation`: taiko ruleset (`Rulesets.Taiko/TaikoSettingsSubsection.cs:45`) and the Ritsu mirror (`Rulesets.Taiko/ToriiTaikoSettings.cs:41`). The mirror's comment says both share one config manager.

Same label, different key:

- "Background dim": Gameplay > Background (`OsuSetting.DimLevel`, `Sec/Gameplay/BackgroundSettings.cs:24`) and Graphics > Layout scaling group (`OsuSetting.ScalingBackgroundDim`, `Sec/Graphics/LayoutSettings.cs:232`).
- "Background blur": Gameplay > Background (`OsuSetting.BlurLevel`) and User Interface > Song Select (`OsuSetting.SongSelectBackgroundBlur`, `Sec/UserInterface/SongSelectSettings.cs:55`). The second one is a checkbox, the first a slider.
- "Max PP" is the header of two subsections: Maintenance (`Sec/Maintenance/PerfectPerformanceSettings.cs:15`) and Debug (`Sec/DebugSettings/PerfectPerformanceCacheSettings.cs:19`).
- Two sections carry a Ritsu name: the "Ritsu" section (`Sec/ToriiSection.cs:20`, literal) and the "Ritsu local profiles" section (header from `LocalPriorityPolicy.GAME_NAME`, not read).
- Exclusive audio appears in Maintenance (section header "Exclusive audio", `Sec/Maintenance/ExclusiveAudioSettings.cs:36`) and in Audio > Devices ("Exclusive audio device access", `Sec/Audio/AudioDevicesSettings.cs:142`, Windows only).

Settings whose subject differs from their section:

- Gameplay > General: "Hit lighting" (graphics label, `Sec/Gameplay/GeneralSettings.cs:35`).
- Gameplay > Beatmap: "Storyboard / video" and "Combo colour normalisation" use Graphics labels (`Sec/Gameplay/BeatmapSettings.cs:50,55`).
- Gameplay > Input: "Gameplay cursor size" uses a Skin label (`Sec/Gameplay/InputSettings.cs:25`).
- Gameplay > Background and Graphics > Layout both carry dim controls.
- Graphics > Renderer: "Input/audio thread rate" and "I am stupid, I ignore warnings and want no limits" are about input and audio threads; "Show latency counter v2" is a performance counter.
- Graphics > Layout: "Background dim" is in a scaling group (`Sec/Graphics/LayoutSettings.cs:230-233`).
- Maintenance > General: "Import files" and "Run latency certifier" are actions whose strings come from the Debug settings strings (`DebugSettingsStrings`).
- Maintenance > Max PP and Max PP's "Precalculation priority": performance worker settings, in Maintenance.
- Maintenance > Exclusive audio: an audio device setting, placed last (source comment at `Sec/Maintenance/MaintenanceSection.cs:33-34` calls it an exit for misbehaving hardware).
- Maintenance > Beatmaps: "Reset ALL beatmap offsets" sits next to delete actions (offsets are otherwise under Audio).
- Skin: "Show hit circle numbers" (a gameplay display setting), "Cycle through favourites only" (a keybind option), and "UI theme" (a UI setting) sit under Skin.
- User Interface > General: "Skin interfaces override the current interface when they exist" (skin setting).
- Input > Mouse: "Disable mouse wheel adjusting volume during gameplay" (an audio setting).
- Ritsu > Gameplay: "Constant hitsound volume" (audio).
- Ritsu > Menus: "Show NSFW profile media" whose hint says "Saved to your account" (an account setting in a section named Ritsu).
- Ritsu > Catalogues: "Beatmap catalogue" (download sources) appears only when `RitsuOffline.Enabled` is true (`Sec/Torii/ToriiSection.cs:33-34`).
- Online is not built when `RitsuOffline.Enabled` is true, while Ritsu > Catalogues is built only in that case, and Ritsu > User Aura, Server and Briefing are built only when it is false (`Sec/Torii/ToriiSection.cs:41-46`, `SettingsOverlay.cs:117`).
- Debug > General: "Show log overlay" is a framework setting.
- Ritsu local profiles: the section uses `LocalProfileManager` bindables, not `OsuSetting` keys, for all of its toggles.

Subsections with a single control (or only actions):

- Ritsu > Catalogues (offline only): 1 control.
- Ritsu > Server (not offline only): 1 control.
- Ritsu > Data source: 1 action button.
- Ritsu > Taiko (mirror): 1 control.
- Ritsu > Android (Android only): 1 control.
- Input > Keyboard bindings: 1 action button ("Configure").
- Input > Touch: 1 control.
- Input > Pen / Tablet (External): 1 control.
- Input > Joystick / Gamepad: 1 control.
- User Interface > Appearance: 1 control.
- Graphics > Video Playback: 1 control.
- Online > Integrations (desktop only): 1 control.
- Maintenance > Exclusive audio: 1 control.
- Maintenance > Scores: 1 action button. Maintenance > Skins: 1. Maintenance > Collections: 1.
- Debug > Max PP: 1 action button. Debug > Interface inspector: 1 action button.

Unlisted in the UI:

- `LocalOnlineLookupSettings` is defined (`client/osu.Game/LocalPriority/LocalPrioritySection.cs:604`) but is not added to any section; the comment at `:372` says the online lookup settings are left out on purpose. Its labels ("Use your online account for beatmap and leaderboard requests while using local profile", "Account used for connectivity") are therefore not shown.
- `PatchSettingsSubsection` has one subclass (`LocalProfileBehaviourSettings`), so Ritsu local profiles has one subsection.

Duplicated labels that are not from the same key are listed above. Two subsections use the header "Max PP" (see above).

New-feature and classic-default markers present in the table: `NewFeatureId` on Use stable font, NSFW profile media, Auto-hide toolbar, Input/audio thread rate, Confirm Retry/Quit, Constant hitsound volume, Skip breaks, Skip breaks single confirmation, Key debounce, Oboe, Latency counter v2, Exclusive audio (WASAPI), Device period. `ApplyClassicDefault` on Score display mode, Always play first combo break sound, Show health display even when you can't fail, Snaking out sliders, Hold-to-confirm activation time, Mod select hotkey style, Automatically focus search text box, Rate-adjusted hit animations (taiko).

## Not resolved and not read

Not resolved:

- `AccountsStrings.PrivacyFriendsOnly` and `PrivacyFriendsOnlyInfo` (`Sec/Online/AlertsAndPrivacySettings.cs:46-47`). The definition is not under `client/`, so the English text was not resolved.
- `LocalPriorityPolicy.GAME_NAME` (header of the Ritsu local profiles section) and `LocalProfileManager.TOP_REPLAYS_EXPORT_COUNT` (value shown as "Export top N replays"; the value was not read).
- Keys not traced: Interface set dropdown, Display dropdown, GC mode dropdown, Aura equipped dropdown, NSFW profile media bindable, accent hue picker (`ToriiMenusSettings.cs:120`), the mouse, pen, joystick and tablet bindables, the audio output device and the volume bindables, Language, Current skin, and the combo colour normalisation bindable.

Not read in full (captions and keys were taken from grep results and the lines cited):

- `Sec/Audio/AudioDevicesSettings.cs` lines 36-60 and 142-237 (only captions and keyword lines).
- `Sec/Input/TabletSettings.cs` and `TabletAreaSelection.cs` (captions only).
- `Sec/Input/KeyBindingPanel.cs` and `KeyBindingsSubsection.cs`: the individual key binding rows are generated from `GlobalActionCategory` and ruleset actions. They are not enumerated here.
- `Sec/DebugSettings/MemorySettings.cs` lines 65-127 (captions and actions only); `ProfilerSettings.cs` (labels only); `PerfectPerformanceCacheSettings.cs:50` container; `InstallationSettings.cs:42-50` container and its `Offline` check at `:32`.
- `Sec/Maintenance/ExclusiveAudioSettings.cs` past the device period hint (`:52-61`).
- `Sec/Maintenance/PerfectPerformanceSettings.cs` lines 30-56 (only the toggle text and the priority dropdown).
- `Sec/Torii/ToriiAuraSettings.cs` preview (`AuraSettingsPreview.cs`) and the "Accent hue" picker.
- `Sec/UserInterface/InterfaceSetSettings.cs` lines 24-31 (key not traced).
- The osu!/taiko/mania ruleset section header names (`RulesetInfo.Name`).
- `OsuGameBase.cs:1011-1027`: only the type switch was read (Tablet on desktop, then Mouse, Joystick, Touch, Pen).
- `AfToggleSection.cs` (generated "Toggle {word}" captions).
- Base classes (`SettingsSection`, `SettingsSubsection`, `SettingsPanel`) and the search/filter behaviour; not read.
- `Overlays/Settings/PotatoModeToggleAndRestart.cs` restart logic (only the caption and key were read).

Not searched outside `client/`: no other solution folder was checked for settings sections.

Nothing was built, tested or run.
