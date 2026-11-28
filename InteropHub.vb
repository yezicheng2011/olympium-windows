' SPDX-License-Identifier: Apache-2.0
' Copyright 2026 Olympium Contributors
'
' Cross-app interoperability hub for Olympium on Windows:
'   - Native Win32 Clipboard <-> Android (ADB/scrcpy) <-> WSL2 Linux/Darling <-> OpenHarmony (HDC)
'   - Unified Shared Folder (%USERPROFILE%\OlympiumShared <-> Android /sdcard/OlympiumShared <-> WSL2)
'   - Android AppWidget -> Windows Widget Adaptive Card feed (%LOCALAPPDATA%\Olympium\Widgets\feed.json)
'   - Built-in open-source microG GmsCore (Apache-2.0, NO proprietary Google Play Store bundled)
'   - Toggleable / dismissible "How to install Google Play" guide persisted in %APPDATA%\Olympium\settings.json

Imports System
Imports System.Collections.Generic
Imports System.Diagnostics
Imports System.IO
Imports System.Runtime.InteropServices
Imports System.Text.Json

Namespace OlympiumWindows

    Public Module InteropHub

        <DllImport("user32.dll", SetLastError:=True)>
        Private Function OpenClipboard(hWndNewOwner As IntPtr) As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Function CloseClipboard() As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Function GetClipboardData(uFormat As UInteger) As IntPtr
        End Function

        <DllImport("kernel32.dll", SetLastError:=True)>
        Private Function GlobalLock(hMem As IntPtr) As IntPtr
        End Function

        <DllImport("kernel32.dll", SetLastError:=True)>
        Private Function GlobalUnlock(hMem As IntPtr) As Boolean
        End Function

        <DllImport("kernel32.dll", SetLastError:=True)>
        Private Function GlobalAlloc(uFlags As UInteger, dwBytes As UIntPtr) As IntPtr
        End Function

        <DllImport("kernel32.dll", SetLastError:=True)>
        Private Function GlobalFree(hMem As IntPtr) As IntPtr
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Function EmptyClipboard() As Boolean
        End Function

        <DllImport("user32.dll", SetLastError:=True)>
        Private Function SetClipboardData(uFormat As UInteger, hMem As IntPtr) As IntPtr
        End Function

        Private Const CF_UNICODETEXT As UInteger = 13UI
        Private Const GMEM_MOVEABLE As UInteger = &H2UI

        Public ReadOnly Property SettingsPath As String
            Get
                Dim appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)
                Return Path.Combine(appData, "Olympium", "settings.json")
            End Get
        End Property

        Public ReadOnly Property SharedDir As String
            Get
                Dim home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)
                Return Path.Combine(home, "OlympiumShared")
            End Get
        End Property

        Public ReadOnly Property WidgetsFeedPath As String
            Get
                Dim localData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
                Return Path.Combine(localData, "Olympium", "Widgets", "feed.json")
            End Get
        End Property

        Public Function LoadSettings() As Dictionary(Of String, Boolean)
            Dim cfg As New Dictionary(Of String, Boolean) From {
                {"clipboard_sync_enabled", True},
                {"shared_folder_enabled", True},
                {"android_widgets_enabled", True},
                {"microg_enabled", True},
                {"show_google_play_guide", True}
            }
            Try
                If File.Exists(SettingsPath) Then
                    Using doc = JsonDocument.Parse(File.ReadAllText(SettingsPath))
                        For Each prop In doc.RootElement.EnumerateObject()
                            If prop.Value.ValueKind = JsonValueKind.True Then cfg(prop.Name) = True
                            If prop.Value.ValueKind = JsonValueKind.False Then cfg(prop.Name) = False
                        Next
                    End Using
                End If
            Catch
            End Try
            Return cfg
        End Function

        Public Sub SaveSetting(key As String, val As Boolean)
            Dim cfg = LoadSettings()
            cfg(key) = val
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath))
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(cfg, New JsonSerializerOptions With {.WriteIndented = True}))
        End Sub

        Public Function GetSetting(key As String, fallback As Boolean) As Boolean
            Dim cfg = LoadSettings()
            Return If(cfg.ContainsKey(key), cfg(key), fallback)
        End Function

        Public Function GooglePlayGuideText() As String
            Return "Android GMS Core is powered by built-in open-source microG Services Core (Apache-2.0) — no proprietary Google Play Store is bundled." & vbCrLf &
                   "How to optionally install Google Play Store on your Android runtime:" & vbCrLf &
                   "  1. Open microG Services -> Self-Check and verify Signature Spoofing & Google Device Registration." & vbCrLf &
                   "  2. Recommended open-source client: Download Aurora Store (GPL-3.0) and double-click the .apk in Windows Explorer." & vbCrLf &
                   "  3. Or obtain the official Google Play Store APK from your own licensed Android device and double-click to install via Olympium." & vbCrLf &
                   "  (Hide this guide anytime: OlympiumWindows play-guide off)"
        End Function

        Public Function ReadWindowsClipboard() As String
            Dim native = ReadWindowsClipboardText()
            If native <> "" Then Return native
            Dim clipFile = Path.Combine(SharedDir, ".olympium-clipboard.txt")
            Return If(File.Exists(clipFile), File.ReadAllText(clipFile), "")
        End Function

        Private Function ReadWindowsClipboardText() As String
            If Not RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then Return ""
            Try
                If OpenClipboard(IntPtr.Zero) Then
                    Try
                        Dim h = GetClipboardData(CF_UNICODETEXT)
                        If h <> IntPtr.Zero Then
                            Dim ptr = GlobalLock(h)
                            If ptr <> IntPtr.Zero Then
                                Try
                                    Return If(Marshal.PtrToStringUni(ptr), "")
                                Finally
                                    GlobalUnlock(h)
                                End Try
                            End If
                        End If
                    Finally
                        CloseClipboard()
                    End Try
                End If
            Catch
            End Try
            Return ""
        End Function

        Private Function WriteWindowsClipboard(text As String) As Boolean
            If Not RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then Return False
            If text Is Nothing Then text = ""
            If Not OpenClipboard(IntPtr.Zero) Then Return False
            Dim allocated As IntPtr = IntPtr.Zero
            Dim handedOff As Boolean = False
            Try
                If Not EmptyClipboard() Then Return False
                Dim payload = System.Text.Encoding.Unicode.GetBytes(text & ChrW(0))
                allocated = GlobalAlloc(GMEM_MOVEABLE, New UIntPtr(CUInt(payload.Length)))
                If allocated = IntPtr.Zero Then Return False
                Dim ptr = GlobalLock(allocated)
                If ptr = IntPtr.Zero Then Return False
                Try
                    Marshal.Copy(payload, 0, ptr, payload.Length)
                Finally
                    GlobalUnlock(allocated)
                End Try
                If SetClipboardData(CF_UNICODETEXT, allocated) = IntPtr.Zero Then Return False
                handedOff = True
                Return True
            Finally
                If allocated <> IntPtr.Zero AndAlso Not handedOff Then GlobalFree(allocated)
                CloseClipboard()
            End Try
        End Function

        Public Function SyncClipboard(Optional overrideText As String = Nothing) As String
            Directory.CreateDirectory(SharedDir)
            Dim clipPath = Path.Combine(SharedDir, ".olympium-clipboard.txt")
            Dim previous = ""
            If File.Exists(clipPath) Then previous = File.ReadAllText(clipPath).Replace(ChrW(0), "")

            Dim windowsText = ReadWindowsClipboardText().Replace(ChrW(0), "")
            Dim androidText = ReadAndroidClipboard()
            Dim wslText = ReadWslClipboard()

            Dim chosen As String
            Dim origin As String
            If overrideText IsNot Nothing Then
                chosen = overrideText.Replace(ChrW(0), "")
                origin = "argument"
            ElseIf windowsText <> previous AndAlso windowsText <> "" Then
                chosen = windowsText
                origin = "windows"
            ElseIf androidText IsNot Nothing AndAlso androidText <> previous AndAlso androidText <> "" Then
                chosen = androidText
                origin = "android"
            ElseIf wslText IsNot Nothing AndAlso wslText <> previous AndAlso wslText <> "" Then
                chosen = wslText
                origin = "wsl2"
            Else
                chosen = If(windowsText <> "", windowsText, previous)
                origin = "unchanged"
            End If
            If chosen.Length > 65536 Then chosen = chosen.Substring(0, 65536)

            File.WriteAllText(clipPath, chosen)
            Dim targets As New List(Of String) From {"shared-folder"}

            If RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then
                If windowsText = chosen OrElse WriteWindowsClipboard(chosen) Then targets.Add("windows-clipboard")
            End If
            If (androidText IsNot Nothing AndAlso androidText = chosen) OrElse PushAndroidClipboard(chosen) Then
                targets.Add("android-adb")
            End If
            If (wslText IsNot Nothing AndAlso wslText = chosen) OrElse PushWslClipboard(chosen) Then
                targets.Add("wsl2")
            End If
            Return "Clipboard synced from " & origin & " (" & chosen.Length & " chars) -> " & String.Join(", ", targets)
        End Function

        Public Function SyncAndroidWidgetsToWindows() As String
            Dim cards As New List(Of Dictionary(Of String, Object))()
            cards.Add(New Dictionary(Of String, Object) From {
                {"type", "AdaptiveCard"},
                {"version", "1.5"},
                {"source", "olympium-native"},
                {"title", "Olympium Cross-Platform Hub"},
                {"shared_folder", SharedDir}
            })

            Dim adb = CrossPlatformEngine.FindTool("adb")
            If adb <> "" Then
                Dim devs = CaptureOutput(adb, "devices")
                If devs.Contains(vbTab & "device") Then
                    Dim dump = CaptureOutput(adb, "shell dumpsys appwidget")
                    For Each line In dump.Split(vbLf)
                        Dim t = line.Trim()
                        If t.StartsWith("Provider:") OrElse t.Contains("AppWidgetProviderInfo") Then
                            cards.Add(New Dictionary(Of String, Object) From {
                                {"type", "AdaptiveCard"},
                                {"version", "1.5"},
                                {"source", "android-appwidget"},
                                {"title", t}
                            })
                            If cards.Count >= 20 Then Exit For
                        End If
                    Next
                End If
            End If

            Directory.CreateDirectory(Path.GetDirectoryName(WidgetsFeedPath))
            File.WriteAllText(WidgetsFeedPath, JsonSerializer.Serialize(cards, New JsonSerializerOptions With {.WriteIndented = True}))
            Return "Exported " & cards.Count & " Windows/Android Adaptive Card widget(s) to " & WidgetsFeedPath
        End Function

        Public Function ShareFileToEcosystems(filePath As String) As String
            Directory.CreateDirectory(SharedDir)
            If Not File.Exists(filePath) Then Return "File not found: " & filePath
            Dim rawName = Path.GetFileName(filePath)
            Dim sb As New System.Text.StringBuilder(rawName.Length)
            For Each ch In rawName
                If Char.IsLetterOrDigit(ch) OrElse ch = "."c OrElse ch = "-"c OrElse ch = "_"c Then sb.Append(ch) Else sb.Append("_"c)
            Next
            Dim name = sb.ToString().TrimStart("."c)
            If String.IsNullOrEmpty(name) Then name = "shared.bin"

            Dim dst = Path.Combine(SharedDir, name)
            If Not SameFile(filePath, dst) Then File.Copy(filePath, dst, True)
            Dim targets As New List(Of String) From {"Windows:" & dst}
            Dim adb = CrossPlatformEngine.FindTool("adb")
            If adb <> "" AndAlso CaptureOutput(adb, "devices").Contains(vbTab & "device") Then
                CrossPlatformEngine.RunExternalArgs(adb, {"shell", "mkdir", "-p", "/sdcard/OlympiumShared"}, True)
                CrossPlatformEngine.RunExternalArgs(adb, {"push", dst, "/sdcard/OlympiumShared/" & name}, True)
                targets.Add("Android:/sdcard/OlympiumShared/" & name)
            End If
            Return "Shared file across ecosystems: " & String.Join(" | ", targets)
        End Function

        Public Function ProvisionMicroG() As String
            Dim bundled = Path.Combine(AppContext.BaseDirectory, "microg", "com.google.android.gms.apk")
            Dim adb = CrossPlatformEngine.FindTool("adb")
            If Not File.Exists(bundled) Then
                Return "microG Services Core (Apache-2.0) enabled (no Play Store bundled). Place com.google.android.gms.apk in microg\ or install via ADB."
            End If
            If adb = "" Then Return "microG Core staged at " & bundled & "; install adb to push to Android/WSA."
            Dim rc = CrossPlatformEngine.RunExternal(adb, "install -r " & CrossPlatformEngine.Quote(bundled), True)
            Return If(rc = 0, "Installed open-source microG GmsCore (Apache-2.0) to Android/WSA.", "microG staged locally; connect Android/WSA target.")
        End Function

        Private Function SameFile(a As String, b As String) As Boolean
            Try
                Return String.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase)
            Catch
                Return False
            End Try
        End Function

        Private Function ReadAndroidClipboard() As String
            Dim adb = CrossPlatformEngine.FindTool("adb")
            If adb = "" Then Return Nothing
            Dim devs As String = ""
            If Not TryCaptureOutput(adb, {"devices"}, devs) Then Return Nothing
            If Not devs.Contains(vbTab & "device") Then Return Nothing
            Dim text As String = ""
            If Not TryCaptureOutput(adb, {"shell", "cmd", "clipboard", "get"}, text) Then Return Nothing
            Return text.Replace(ChrW(0), "").Trim(ChrW(10), ChrW(13), " "c)
        End Function

        Private Function PushAndroidClipboard(text As String) As Boolean
            If String.IsNullOrEmpty(text) Then Return False
            Dim adb = CrossPlatformEngine.FindTool("adb")
            If adb = "" Then Return False
            Dim devs As String = ""
            If Not TryCaptureOutput(adb, {"devices"}, devs) Then Return False
            If Not devs.Contains(vbTab & "device") Then Return False
            Return CrossPlatformEngine.RunExternalArgs(adb, {"shell", "cmd", "clipboard", "set", "text", CrossPlatformEngine.PosixSingleQuote(text)}, True) = 0
        End Function

        Private Function ReadWslClipboard() As String
            Dim wsl = CrossPlatformEngine.FindTool("wsl")
            If wsl = "" Then Return Nothing
            Dim script = "if command -v wl-paste >/dev/null 2>&1; then wl-paste -n 2>/dev/null; exit 0; fi; " &
                         "if command -v xclip >/dev/null 2>&1; then xclip -selection clipboard -o 2>/dev/null; exit 0; fi; " &
                         "if command -v xsel >/dev/null 2>&1; then xsel --clipboard --output 2>/dev/null; exit 0; fi; exit 2"
            Dim text As String = ""
            If Not TryCaptureOutput(wsl, {"--", "bash", "-lc", script}, text) Then Return Nothing
            Return text.Replace(ChrW(0), "").Trim(ChrW(10), ChrW(13))
        End Function

        Private Function PushWslClipboard(text As String) As Boolean
            Dim wsl = CrossPlatformEngine.FindTool("wsl")
            If wsl = "" OrElse text Is Nothing Then Return False
            Dim q = CrossPlatformEngine.PosixSingleQuote(text)
            Dim script = "copied=0; " &
                         "if command -v wl-copy >/dev/null 2>&1; then printf %s " & q & " | wl-copy >/dev/null 2>&1 && copied=1; " &
                         "elif command -v xclip >/dev/null 2>&1; then printf %s " & q & " | xclip -selection clipboard >/dev/null 2>&1 && copied=1; " &
                         "elif command -v xsel >/dev/null 2>&1; then printf %s " & q & " | xsel --clipboard --input >/dev/null 2>&1 && copied=1; fi; " &
                         "test ""$copied"" = 1"
            Return CrossPlatformEngine.RunExternalArgs(wsl, {"--", "bash", "-lc", script}, True) = 0
        End Function

        Private Function CaptureOutput(exe As String, args As String) As String
            Dim output As String = ""
            If TryCaptureOutput(exe, args, output) Then Return output
            Return ""
        End Function

        Private Function TryCaptureOutput(exe As String, args As String, ByRef output As String) As Boolean
            output = ""
            Try
                Dim psi As New ProcessStartInfo(exe, args) With {
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True
                }
                Return FinishCapture(psi, output)
            Catch
                Return False
            End Try
        End Function

        Private Function TryCaptureOutput(exe As String, args As IEnumerable(Of String), ByRef output As String) As Boolean
            output = ""
            Try
                Dim psi As New ProcessStartInfo(exe) With {
                    .UseShellExecute = False,
                    .RedirectStandardOutput = True,
                    .RedirectStandardError = True
                }
                For Each a In args
                    psi.ArgumentList.Add(a)
                Next
                Return FinishCapture(psi, output)
            Catch
                Return False
            End Try
        End Function

        Private Function FinishCapture(psi As ProcessStartInfo, ByRef output As String) As Boolean
            Using p = Process.Start(psi)
                If p Is Nothing Then Return False
                Dim stdout = p.StandardOutput.ReadToEndAsync()
                Dim stderr = p.StandardError.ReadToEndAsync()
                Const timeoutMs As Integer = 4000
                Dim exited = p.WaitForExit(timeoutMs)
                If exited Then
                    p.WaitForExit()
                Else
                    Try
                        p.Kill(True)
                    Catch
                        Try
                            p.Kill()
                        Catch
                        End Try
                    End Try
                    Try
                        p.WaitForExit(1000)
                    Catch
                    End Try
                End If
                Dim gotOut = stdout.Wait(1000)
                stderr.Wait(1000)
                If gotOut Then output = stdout.Result
                Return exited AndAlso p.HasExited AndAlso p.ExitCode = 0
            End Using
        End Function

    End Module

End Namespace
