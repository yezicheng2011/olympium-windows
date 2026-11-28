' SPDX-License-Identifier: Apache-2.0
' Copyright 2026 Olympium Contributors

Imports System
Imports System.Diagnostics
Imports System.IO
Imports System.IO.Compression
Imports System.Runtime.InteropServices
Imports System.Text

Namespace OlympiumWindows

    Public Enum WinPackageKind
        Unknown
        WindowsExe
        WindowsMsi
        LinuxElf
        DebianDeb
        RpmPackage
        MacDmg
        MacPkg
        MacAppBundle
        MacMachO
        AndroidApk
        OpenHarmonyHap
    End Enum

    Public Class WinInspection
        Public Property FilePath As String = ""
        Public Property Kind As WinPackageKind = WinPackageKind.Unknown
        Public Property TargetOs As String = "Unknown"
        Public Property Architecture As String = "unknown"
        Public Property Bits As Integer = 0
        Public Property NeedsCrossArch As Boolean = False
        Public Property Plan As String = ""
    End Class

    Public Module CrossPlatformEngine

        Public Function HostArch() As String
            Select Case RuntimeInformation.OSArchitecture
                Case Architecture.X64 : Return "x86_64"
                Case Architecture.X86 : Return "i386"
                Case Architecture.Arm64 : Return "arm64"
                Case Architecture.Arm : Return "armhf"
                Case Else : Return "x86_64"
            End Select
        End Function

        Public Function Inspect(path As String) As WinInspection
            Dim info As New WinInspection() With {.FilePath = path}
            If String.IsNullOrEmpty(path) Then Return info

            If Directory.Exists(path) AndAlso path.EndsWith(".app", StringComparison.OrdinalIgnoreCase) Then
                info.Kind = WinPackageKind.MacAppBundle
                info.TargetOs = "macOS"
                info.Architecture = "universal2"
                info.Bits = 64
                info.Plan = "WSL2 + Darling GUI (Intel/Universal2/M-series bridge) + WSLg"
                Return info
            End If

            If Not File.Exists(path) Then Return info
            Dim ext = System.IO.Path.GetExtension(path).ToLowerInvariant()
            Dim hdr(4095) As Byte
            Dim nRead As Integer = 0
            Try
                Using fs = File.OpenRead(path)
                    nRead = fs.Read(hdr, 0, hdr.Length)
                End Using
            Catch
                Return info
            End Try

            If ext = ".msi" OrElse (nRead >= 4 AndAlso hdr(0) = &HD0 AndAlso hdr(1) = &HCF AndAlso hdr(2) = &H11 AndAlso hdr(3) = &HE0) Then
                info.Kind = WinPackageKind.WindowsMsi
                info.TargetOs = "Windows"
                info.Architecture = HostArch()
                info.Bits = 64
                info.Plan = "Native Windows Installer (msiexec /i)"
                Return info
            End If

            If ext = ".deb" Then
                info.Kind = WinPackageKind.DebianDeb
                info.TargetOs = "Linux"
                info.Architecture = GuessArch(path, "x86_64")
                info.Bits = If(info.Architecture = "i386" OrElse info.Architecture = "armhf", 32, 64)
                info.NeedsCrossArch = (info.Architecture <> HostArch())
                info.Plan = "WSL2 + WSLg sandboxed dpkg-deb + qemu-user-static (" & info.Architecture & ")"
                Return info
            End If

            If ext = ".rpm" Then
                info.Kind = WinPackageKind.RpmPackage
                info.TargetOs = "Linux"
                info.Architecture = GuessArch(path, "x86_64")
                info.Bits = If(info.Architecture = "i386" OrElse info.Architecture = "armhf", 32, 64)
                info.NeedsCrossArch = (info.Architecture <> HostArch())
                info.Plan = "WSL2 + WSLg sandboxed rpm2cpio + qemu-user-static (" & info.Architecture & ")"
                Return info
            End If

            If ext = ".apk" Then
                info.Kind = WinPackageKind.AndroidApk
                info.TargetOs = "Android"
                info.Architecture = InspectZipAbis(path)
                info.Bits = 64
                info.Plan = "Windows Subsystem for Android (WSA) or slim ADB + scrcpy"
                Return info
            End If

            If ext = ".hap" Then
                info.Kind = WinPackageKind.OpenHarmonyHap
                info.TargetOs = "OpenHarmony"
                info.Architecture = InspectZipAbis(path)
                info.Bits = 64
                info.Plan = "Slim OpenHarmony HDC install / local staging (no full OS image)"
                Return info
            End If

            If ext = ".dmg" OrElse ext = ".pkg" Then
                info.Kind = If(ext = ".dmg", WinPackageKind.MacDmg, WinPackageKind.MacPkg)
                info.TargetOs = "macOS"
                info.Architecture = GuessArch(path, "universal2")
                info.Bits = 64
                info.Plan = "Confined unpack -> WSL2 Darling GUI + WSLg"
                Return info
            End If

            ' ELF magic
            If nRead >= 20 AndAlso hdr(0) = &H7F AndAlso hdr(1) = Asc("E"c) AndAlso hdr(2) = Asc("L"c) AndAlso hdr(3) = Asc("F"c) Then
                info.Kind = WinPackageKind.LinuxElf
                info.TargetOs = "Linux"
                info.Bits = If(hdr(4) = 1, 32, 64)
                Dim mach = BitConverter.ToUInt16(hdr, 18)
                Select Case mach
                    Case 3 : info.Architecture = "i386"
                    Case 62 : info.Architecture = "x86_64"
                    Case 40 : info.Architecture = "armhf"
                    Case 183 : info.Architecture = "arm64"
                    Case Else : info.Architecture = "elf-" & mach.ToString()
                End Select
                info.NeedsCrossArch = (info.Architecture <> HostArch())
                info.Plan = "WSL2 + qemu-user-static (" & info.Architecture & " on " & HostArch() & ") + WSLg"
                Return info
            End If

            ' PE magic
            If nRead >= 64 AndAlso hdr(0) = Asc("M"c) AndAlso hdr(1) = Asc("Z"c) Then
                info.Kind = WinPackageKind.WindowsExe
                info.TargetOs = "Windows"
                InspectPe(path, info)
                Dim nativeOk = (info.Architecture = HostArch()) OrElse
                               (HostArch() = "x86_64" AndAlso info.Architecture = "i386") OrElse
                               (HostArch() = "arm64" AndAlso (info.Architecture = "x86_64" OrElse info.Architecture = "i386" OrElse info.Architecture = "armhf"))
                info.NeedsCrossArch = Not nativeOk
                info.Plan = If(nativeOk,
                    "Native Windows execution (" & info.Architecture & " via Win32/WoW64/Prism)",
                    "Cross-arch Windows execution via WSL2/QEMU bridge (" & info.Architecture & " on " & HostArch() & ")")
                Return info
            End If

            ' Mach-O magic
            If nRead >= 16 Then
                Dim mBE As UInteger = (CUInt(hdr(0)) << 24) Or (CUInt(hdr(1)) << 16) Or (CUInt(hdr(2)) << 8) Or CUInt(hdr(3))
                If mBE = &HCAFEBABEUI OrElse mBE = &HFEEDFACFUI OrElse mBE = &HCFFAEDFEUI OrElse mBE = &HFEEDFACEUI OrElse mBE = &HCEFAEDFEUI Then
                    info.Kind = WinPackageKind.MacMachO
                    info.TargetOs = "macOS"
                    info.Architecture = If(mBE = &HCAFEBABEUI, "universal2", "x86_64/arm64")
                    info.Bits = 64
                    info.Plan = "WSL2 Darling GUI (Intel/Universal2/ARM64 bridge)"
                    Return info
                End If
            End If

            Return info
        End Function

        Private Sub InspectPe(path As String, info As WinInspection)
            info.Architecture = "x86_64"
            info.Bits = 64
            Try
                Using fs = File.OpenRead(path)
                    Dim offBuf(3) As Byte
                    fs.Seek(60, SeekOrigin.Begin)
                    If fs.Read(offBuf, 0, 4) < 4 Then Return
                    Dim peOff = BitConverter.ToInt32(offBuf, 0)
                    If peOff < 0 OrElse peOff + 6 > fs.Length Then Return
                    Dim pe(5) As Byte
                    fs.Seek(peOff, SeekOrigin.Begin)
                    If fs.Read(pe, 0, 6) < 6 Then Return
                    If pe(0) = Asc("P"c) AndAlso pe(1) = Asc("E"c) Then
                        Select Case BitConverter.ToUInt16(pe, 4)
                            Case &H14C : info.Architecture = "i386" : info.Bits = 32
                            Case &H8664 : info.Architecture = "x86_64" : info.Bits = 64
                            Case &H1C0, &H1C4 : info.Architecture = "armhf" : info.Bits = 32
                            Case &HAA64 : info.Architecture = "arm64" : info.Bits = 64
                        End Select
                    End If
                End Using
            Catch
            End Try
        End Sub

        Private Function InspectZipAbis(path As String) As String
            Try
                Using z = ZipFile.OpenRead(path)
                    Dim abis As New System.Collections.Generic.HashSet(Of String)()
                    For Each e In z.Entries
                        If e.FullName.StartsWith("lib/", StringComparison.OrdinalIgnoreCase) OrElse e.FullName.StartsWith("libs/", StringComparison.OrdinalIgnoreCase) Then
                            Dim parts = e.FullName.Split("/"c)
                            If parts.Length >= 3 Then abis.Add(parts(1))
                        End If
                    Next
                    If abis.Count > 0 Then Return String.Join(", ", abis)
                End Using
            Catch
            End Try
            Return "universal"
        End Function

        Private Function GuessArch(path As String, fallback As String) As String
            Dim lower = System.IO.Path.GetFileName(path).ToLowerInvariant()
            If lower.Contains("arm64") OrElse lower.Contains("aarch64") Then Return "arm64"
            If lower.Contains("armhf") OrElse lower.Contains("armv7") Then Return "armhf"
            If lower.Contains("i386") OrElse lower.Contains("x86.") OrElse lower.Contains("win32") Then Return "i386"
            If lower.Contains("amd64") OrElse lower.Contains("x86_64") OrElse lower.Contains("x64") Then Return "x86_64"
            Return fallback
        End Function

        Public Function FindTool(exeName As String) As String
            Dim pathEnv = Environment.GetEnvironmentVariable("PATH")
            If String.IsNullOrEmpty(pathEnv) Then Return ""
            Dim sep = Path.PathSeparator
            For Each dirPath In pathEnv.Split(sep)
                If String.IsNullOrEmpty(dirPath) Then Continue For
                Dim c1 = Path.Combine(dirPath, exeName)
                If File.Exists(c1) Then Return c1
                If RuntimeInformation.IsOSPlatform(OSPlatform.Windows) AndAlso Not exeName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) Then
                    Dim c2 = c1 & ".exe"
                    If File.Exists(c2) Then Return c2
                End If
            Next
            Return ""
        End Function

        Public Function ToWslPath(winPath As String) As String
            Dim full = Path.GetFullPath(winPath)
            If full.Length >= 2 AndAlso full(1) = ":"c Then
                Dim drive = Char.ToLowerInvariant(full(0))
                Dim rest = full.Substring(2).Replace("\"c, "/"c)
                Return "/mnt/" & drive & rest
            End If
            Return full.Replace("\"c, "/"c)
        End Function

        Public Function PosixSingleQuote(s As String) As String
            If String.IsNullOrEmpty(s) Then Return "''"
            Return "'" & s.Replace(ChrW(0), "").Replace("'", "'""'""'") & "'"
        End Function

        Public Function Quote(s As String) As String
            Return """" & s.Replace("""", "\""") & """"
        End Function

        Public Function RunExternalArgs(exe As String, args As System.Collections.Generic.IEnumerable(Of String), Optional waitForExit As Boolean = True) As Integer
            Dim psi As New ProcessStartInfo(exe) With {.UseShellExecute = False}
            For Each a In args
                psi.ArgumentList.Add(a)
            Next
            Using p = Process.Start(psi)
                If p Is Nothing Then Return 127
                If Not waitForExit Then Return 0
                p.WaitForExit()
                Return p.ExitCode
            End Using
        End Function

        Public Function RunExternal(exe As String, args As String, Optional waitForExit As Boolean = True) As Integer
            Dim psi As New ProcessStartInfo(exe, args)
            psi.UseShellExecute = False
            Using p = Process.Start(psi)
                If p Is Nothing Then Return 127
                If Not waitForExit Then Return 0
                p.WaitForExit()
                Return p.ExitCode
            End Using
        End Function

        Private Sub SafeExtractZip(zipPath As String, destDir As String)
            Dim fullRoot = Path.GetFullPath(destDir).TrimEnd(Path.DirectorySeparatorChar) & Path.DirectorySeparatorChar
            Directory.CreateDirectory(destDir)
            Const maxTotalBytes As Long = 256L * 1024L * 1024L
            Const maxEntries As Integer = 8192
            Dim totalBytes As Long = 0
            Dim count As Integer = 0
            Using z = ZipFile.OpenRead(zipPath)
                For Each entry In z.Entries
                    count += 1
                    If count > maxEntries Then Throw New InvalidOperationException("Archive exceeds maximum entry count.")
                    Dim outPath = Path.GetFullPath(Path.Combine(destDir, entry.FullName))
                    If Not outPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) Then
                        Throw New InvalidOperationException("Blocked Zip-Slip path traversal entry: " & entry.FullName)
                    End If
                    If entry.FullName.EndsWith("/") Then
                        Directory.CreateDirectory(outPath)
                    Else
                        Directory.CreateDirectory(Path.GetDirectoryName(outPath))
                        Using src = entry.Open(), dst = File.Create(outPath)
                            Dim buf(8191) As Byte
                            Dim n As Integer
                            Do
                                n = src.Read(buf, 0, buf.Length)
                                If n <= 0 Then Exit Do
                                totalBytes += n
                                If totalBytes > maxTotalBytes Then Throw New InvalidOperationException("Archive exceeds 256 MB safety limit.")
                                dst.Write(buf, 0, n)
                            Loop
                        End Using
                    End If
                Next
            End Using
        End Sub

        Public Function OpenAndRun(targetPath As String, ByRef statusMsg As String) As Integer
            Dim info = Inspect(targetPath)
            Select Case info.Kind
                Case WinPackageKind.WindowsExe
                    If Not info.NeedsCrossArch AndAlso RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then
                        Dim psi As New ProcessStartInfo(info.FilePath) With {.UseShellExecute = True}
                        Process.Start(psi)
                        statusMsg = "Launched Windows app natively (" & info.Architecture & ")."
                        Return 0
                    End If
                    statusMsg = "Cross-arch Windows binary (" & info.Architecture & " on " & HostArch() & "): launching via WSL2/QEMU-Wine bridge."
                    Return RunViaWsl("olympium-linux open " & PosixSingleQuote(ToWslPath(info.FilePath)), statusMsg)

                Case WinPackageKind.WindowsMsi
                    If RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then
                        statusMsg = "Launching native Windows Installer (msiexec)."
                        Return RunExternalArgs("msiexec.exe", {"/i", info.FilePath}, False)
                    End If
                    statusMsg = "MSI native execution requires Windows host."
                    Return 1

                Case WinPackageKind.LinuxElf, WinPackageKind.DebianDeb, WinPackageKind.RpmPackage
                    Dim wslPath = PosixSingleQuote(ToWslPath(info.FilePath))
                    Dim qemu = QemuNameForArch(info.Architecture)
                    Dim cmd As String
                    If info.Kind = WinPackageKind.LinuxElf Then
                        cmd = "chmod +x " & wslPath & " && " & If(info.NeedsCrossArch, qemu & " ", "") & wslPath
                    ElseIf info.Kind = WinPackageKind.DebianDeb Then
                        cmd = BuildExtractAndLaunch("deb", info, wslPath)
                    Else
                        cmd = BuildExtractAndLaunch("rpm", info, wslPath)
                    End If
                    Return RunViaWsl(cmd, statusMsg)

                Case WinPackageKind.AndroidApk
                    Dim adb = FindTool("adb")
                    Dim scrcpy = FindTool("scrcpy")
                    If adb = "" Then
                        statusMsg = "adb.exe not found in PATH. Install slim Android Platform-Tools + scrcpy (or enable WSA)."
                        Return 1
                    End If
                    Dim rc = RunExternalArgs(adb, {"install", "-r", info.FilePath}, True)
                    If rc <> 0 Then
                        statusMsg = "No Android device/WSA target connected (adb exit " & rc & ")."
                        Return rc
                    End If
                    If scrcpy <> "" Then RunExternalArgs(scrcpy, {"--window-title", "Olympium Android"}, False)
                    statusMsg = "Installed APK via slim ADB" & If(scrcpy <> "", " and opened scrcpy window.", ".")
                    Return 0

                Case WinPackageKind.OpenHarmonyHap
                    Dim hdc = FindTool("hdc")
                    If hdc <> "" Then
                        Dim rc = RunExternalArgs(hdc, {"install", "-r", info.FilePath}, True)
                        If rc = 0 Then
                            statusMsg = "Installed OpenHarmony HAP via slim HDC."
                            Return 0
                        End If
                    End If
                    Dim stage = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                                             "Olympium", "hap", Path.GetFileNameWithoutExtension(info.FilePath))
                    SafeExtractZip(info.FilePath, stage)
                    statusMsg = "Unpacked OpenHarmony HAP locally to " & stage & " (connect HDC target to launch)."
                    Return 0

                Case WinPackageKind.MacAppBundle, WinPackageKind.MacDmg, WinPackageKind.MacPkg, WinPackageKind.MacMachO
                    Dim wslPath = PosixSingleQuote(ToWslPath(info.FilePath))
                    Dim cmd = "darling shell open " & wslPath
                    Return RunViaWsl(cmd, statusMsg)

                Case Else
                    statusMsg = "Unsupported format: " & targetPath
                    Return 2
            End Select
        End Function

        Private Function SanitizeStageName(path As String) As String
            Dim raw = If(path, "")
            Dim slash = Math.Max(raw.LastIndexOf("/"c), raw.LastIndexOf("\"c))
            If slash >= 0 AndAlso slash < raw.Length - 1 Then raw = raw.Substring(slash + 1)
            Dim dot = raw.LastIndexOf("."c)
            If dot > 0 Then raw = raw.Substring(0, dot)
            If String.IsNullOrEmpty(raw) Then Return "package"
            Dim sb As New StringBuilder(raw.Length)
            For Each ch In raw
                If Char.IsLetterOrDigit(ch) OrElse ch = "."c OrElse ch = "-"c OrElse ch = "_"c Then
                    sb.Append(ch)
                Else
                    sb.Append("_"c)
                End If
            Next
            Dim name = sb.ToString().Trim("."c, "-"c, "_"c)
            If String.IsNullOrEmpty(name) Then name = "package"
            If name.Length > 80 Then name = name.Substring(0, 80)
            Return name
        End Function

        ' Extract a .deb/.rpm without running maintainer scripts, strip SUID/SGID,
        ' then launch the matching usr/bin executable (qemu-user-static when cross-arch).
        Private Function BuildExtractAndLaunch(kind As String, info As WinInspection, wslPath As String) As String
            Dim stageName = SanitizeStageName(info.FilePath)
            Dim folder = If(kind = "rpm", "rpm", "deb")
            Dim stage = """$HOME/.local/share/olympium/" & folder & "/" & stageName & """"
            Dim extract As String
            If kind = "rpm" Then
                extract = "cd ""$stage"" && rpm2cpio " & wslPath & " | cpio -idm --no-absolute-filenames --quiet"
            Else
                extract = "dpkg-deb -x " & wslPath & " ""$stage"""
            End If
            Dim qemu = If(info.NeedsCrossArch, QemuNameForArch(info.Architecture) & " ", "")
            Dim prefer = PosixSingleQuote(stageName)
            Return "stage=" & stage &
                " && rm -rf ""$stage"" && mkdir -p ""$stage""" &
                " && " & extract &
                " && chmod -R u-s,g-s ""$stage""" &
                " && preferred="""" && first=""""" &
                " && for dir in ""$stage/usr/bin"" ""$stage/usr/local/bin"" ""$stage/usr/games"" ""$stage/bin""; do" &
                " if [ -d ""$dir"" ]; then for f in ""$dir""/*; do" &
                " if [ -f ""$f"" ] && [ -x ""$f"" ]; then" &
                " if [ -z ""$first"" ]; then first=""$f""; fi;" &
                " base=$(basename ""$f"");" &
                " if [ ""$base"" = " & prefer & " ]; then preferred=""$f""; break 2; fi;" &
                " fi; done; fi; done" &
                " && bin=""${preferred:-$first}""" &
                " && if [ -n ""$bin"" ]; then exec " & qemu & """$bin"";" &
                " else echo ""Olympium extracted the package but found no executable to launch."" >&2; exit 3; fi"
        End Function

        Private Function RunViaWsl(bashCmd As String, ByRef statusMsg As String) As Integer
            Dim wsl = FindTool("wsl")
            If wsl = "" Then
                statusMsg = "WSL2 not detected on host. Run 'wsl --install' once to enable cross-arch Linux/Darling execution."
                Return 1
            End If
            statusMsg = "Dispatched to WSL2 + WSLg bridge: " & bashCmd
            Return RunExternalArgs(wsl, {"--", "bash", "-lc", bashCmd}, False)
        End Function

        Private Function QemuNameForArch(arch As String) As String
            Select Case arch
                Case "arm64" : Return "qemu-aarch64-static"
                Case "armhf" : Return "qemu-arm-static"
                Case "i386" : Return "qemu-i386-static"
                Case Else : Return "qemu-x86_64-static"
            End Select
        End Function

        Public Function StatusReport() As String
            Dim sb As New StringBuilder()
            sb.AppendLine("Olympium for Windows — Runtime Capabilities")
            sb.AppendLine("  Host OS           : " & RuntimeInformation.OSDescription)
            sb.AppendLine("  Host Architecture : " & HostArch())
            sb.AppendLine("  Native Win32/MSI  : ready (Win32 / WoW64 / ARM64 Prism)")
            sb.AppendLine("  WSL2 + Cross-Arch : " & If(FindTool("wsl") <> "", "ready (wsl.exe)", "not installed (run wsl --install)"))
            sb.AppendLine("  Android Slim      : adb=" & Tag(FindTool("adb")) & " | scrcpy=" & Tag(FindTool("scrcpy")))
            sb.AppendLine("  OpenHarmony Slim  : hdc=" & Tag(FindTool("hdc")))
            sb.AppendLine("  macOS Darling     : routed via WSL2 Darling GUI + WSLg")
            Return sb.ToString()
        End Function

        Private Function Tag(v As String) As String
            Return If(String.IsNullOrEmpty(v), "missing", "ready")
        End Function

    End Module

End Namespace
