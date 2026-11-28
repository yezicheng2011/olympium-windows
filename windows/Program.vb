' SPDX-License-Identifier: Apache-2.0
' Copyright 2026 Olympium Contributors

Imports System
Imports System.IO
Imports System.Runtime.InteropServices

Namespace OlympiumWindows

    Public Module Program

        Public Function Main(args As String()) As Integer
            If args Is Nothing OrElse args.Length = 0 Then
                Dim summary = CrossPlatformEngine.StatusReport() & vbCrLf &
                              "Double-click any .exe/.msi/.deb/.rpm/.apk/.hap/.dmg/.pkg/.elf file to install & run natively." & vbCrLf &
                              "Run 'OlympiumWindows register' once to bind Windows Explorer double-click handlers."
                If RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then
                    FileAssociation.MessageBoxW(IntPtr.Zero, summary, "Olympium for Windows", &H40UI)
                Else
                    Console.WriteLine(summary)
                End If
                Return 0
            End If

            Dim cmd = args(0).ToLowerInvariant()
            Select Case cmd
                Case "--help", "-h", "help"
                    PrintHelp()
                    Return 0
                Case "status"
                    Console.Write(CrossPlatformEngine.StatusReport())
                    Console.WriteLine("  Shared Clipboard  : " & If(InteropHub.GetSetting("clipboard_sync_enabled", True), "enabled (Win32 <-> Android <-> WSL2)", "disabled"))
                    Console.WriteLine("  Shared Folder     : " & InteropHub.SharedDir)
                    Console.WriteLine("  Android Widgets   : " & If(InteropHub.GetSetting("android_widgets_enabled", True), "enabled (Windows Adaptive Card feed)", "disabled"))
                    Console.WriteLine("  Android microG    : built-in Apache-2.0 GmsCore (no Play Store bundled)")
                    Console.WriteLine("  Google Play Guide : " & If(InteropHub.GetSetting("show_google_play_guide", True), "shown (hide via: OlympiumWindows play-guide off)", "hidden"))
                    If InteropHub.GetSetting("show_google_play_guide", True) Then
                        Console.WriteLine()
                        Console.WriteLine(InteropHub.GooglePlayGuideText())
                    End If
                    Return 0
                Case "clip-sync"
                    Dim txt = If(args.Length > 1, String.Join(" ", args, 1, args.Length - 1), Nothing)
                    Console.WriteLine(InteropHub.SyncClipboard(txt))
                    Return 0
                Case "share-file"
                    If args.Length < 2 Then
                        Console.Error.WriteLine("Usage: OlympiumWindows share-file <path>")
                        Return 2
                    End If
                    Console.WriteLine(InteropHub.ShareFileToEcosystems(args(1)))
                    Return 0
                Case "widgets"
                    Console.WriteLine(InteropHub.SyncAndroidWidgetsToWindows())
                    Return 0
                Case "microg-setup"
                    Console.WriteLine(InteropHub.ProvisionMicroG())
                    Return 0
                Case "play-guide"
                    Dim act = If(args.Length > 1, args(1).ToLowerInvariant(), "show")
                    If act = "off" OrElse act = "hide" Then
                        InteropHub.SaveSetting("show_google_play_guide", False)
                        Console.WriteLine("Google Play manual setup guide hidden in Settings.")
                    ElseIf act = "on" OrElse act = "show" Then
                        InteropHub.SaveSetting("show_google_play_guide", True)
                        Console.WriteLine(InteropHub.GooglePlayGuideText())
                    Else
                        Console.WriteLine("show_google_play_guide=" & InteropHub.GetSetting("show_google_play_guide", True).ToString().ToLowerInvariant())
                    End If
                    Return 0
                Case "register"
                    Dim msg As String = ""
                    Dim rc = FileAssociation.RegisterAssociations(msg)
                    Console.WriteLine(msg)
                    Return rc
                Case "probe"
                    If args.Length < 2 Then
                        Console.Error.WriteLine("Usage: OlympiumWindows probe <file>")
                        Return 2
                    End If
                    Dim info = CrossPlatformEngine.Inspect(args(1))
                    Console.WriteLine("File         : " & info.FilePath)
                    Console.WriteLine("Kind         : " & info.Kind.ToString())
                    Console.WriteLine("Target OS    : " & info.TargetOs)
                    Console.WriteLine("Architecture : " & info.Architecture & If(info.Bits > 0, " (" & info.Bits & "-bit)", ""))
                    Console.WriteLine("Cross-Arch   : " & info.NeedsCrossArch.ToString().ToLowerInvariant())
                    Console.WriteLine("Plan         : " & info.Plan)
                    Return 0
                Case "open", "install", "run"
                    If args.Length < 2 Then
                        Console.Error.WriteLine("Usage: OlympiumWindows " & cmd & " <file>")
                        Return 2
                    End If
                    Dim msg As String = ""
                    Dim rc = CrossPlatformEngine.OpenAndRun(args(1), msg)
                    Console.WriteLine(msg)
                    Return rc
                Case Else
                    If File.Exists(args(0)) OrElse Directory.Exists(args(0)) Then
                        Dim msg As String = ""
                        Dim rc = CrossPlatformEngine.OpenAndRun(args(0), msg)
                        Console.WriteLine(msg)
                        Return rc
                    End If
                    Console.Error.WriteLine("Unknown command: " & args(0))
                    PrintHelp()
                    Return 2
            End Select
        End Function

        Private Sub PrintHelp()
            Console.WriteLine("Olympium for Windows — Universal Cross-Platform Application Suite")
            Console.WriteLine("Usage:")
            Console.WriteLine("  OlympiumWindows                     Show status & desktop dialog")
            Console.WriteLine("  OlympiumWindows open <file>         Double-click install & run (.exe/.msi/.deb/.rpm/.apk/.hap/.dmg/.pkg/ELF)")
            Console.WriteLine("  OlympiumWindows probe <file>        Inspect binary format, OS, and 32/64-bit architecture")
            Console.WriteLine("  OlympiumWindows register            Register Explorer double-click file associations (HKCU)")
            Console.WriteLine("  OlympiumWindows status              Show host & WSL2/WSA/ADB/scrcpy/HDC/Darling status")
        End Sub

    End Module

End Namespace
