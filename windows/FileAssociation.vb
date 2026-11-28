' SPDX-License-Identifier: Apache-2.0
' Copyright 2026 Olympium Contributors

Imports System
Imports System.Diagnostics
Imports System.IO
Imports System.Runtime.InteropServices

Namespace OlympiumWindows

    Public Module FileAssociation

        Private ReadOnly Extensions As String() = {
            ".deb", ".rpm", ".apk", ".hap", ".dmg", ".pkg", ".appimage", ".elf"
        }

        <DllImport("shell32.dll", CharSet:=CharSet.Auto, SetLastError:=True)>
        Private Sub SHChangeNotify(wEventId As UInteger, uFlags As UInteger, dwItem1 As IntPtr, dwItem2 As IntPtr)
        End Sub

        <DllImport("user32.dll", CharSet:=CharSet.Unicode)>
        Public Function MessageBoxW(hWnd As IntPtr, text As String, caption As String, uType As UInteger) As Integer
        End Function

        Public Function RegisterAssociations(ByRef msg As String) As Integer
            If Not RuntimeInformation.IsOSPlatform(OSPlatform.Windows) Then
                msg = "Windows Registry file association registration runs on Windows hosts (HKCU\Software\Classes)."
                Return 0
            End If

            Dim exePath = If(Environment.ProcessPath, Path.Combine(AppContext.BaseDirectory, "OlympiumWindows.exe"))
            Dim iconPath = Path.Combine(AppContext.BaseDirectory, "assets", "olympium.ico")
            If Not File.Exists(iconPath) Then iconPath = exePath & ",0"

            Try
                ' Register ProgID Olympium.Package under HKCU\Software\Classes (no UAC admin needed!)
                RegAdd("HKCU\Software\Classes\Olympium.Package", "", "Olympium Cross-Platform Package")
                RegAdd("HKCU\Software\Classes\Olympium.Package\DefaultIcon", "", iconPath)
                RegAdd("HKCU\Software\Classes\Olympium.Package\shell\open\command", "", """" & exePath & """ open ""%1""")

                For Each ext In Extensions
                    RegAdd("HKCU\Software\Classes\" & ext, "", "Olympium.Package")
                Next

                ' Also add native context menu item for .exe and .msi
                RegAdd("HKCU\Software\Classes\exefile\shell\OlympiumRun", "", "Install & Run with Olympium")
                RegAdd("HKCU\Software\Classes\exefile\shell\OlympiumRun", "Icon", iconPath)
                RegAdd("HKCU\Software\Classes\exefile\shell\OlympiumRun\command", "", """" & exePath & """ open ""%1""")

                SHChangeNotify(&H8000000UI, 0UI, IntPtr.Zero, IntPtr.Zero)
                msg = "Registered native double-click associations for " & String.Join(", ", Extensions) & " in HKCU\Software\Classes."
                Return 0
            Catch ex As Exception
                msg = "Failed to register file associations: " & ex.Message
                Return 1
            End Try
        End Function

        Private Sub RegAdd(key As String, valueName As String, data As String)
            Dim valArg = If(String.IsNullOrEmpty(valueName), "/ve", "/v """ & valueName & """")
            Dim psi As New ProcessStartInfo("reg.exe", "add """ & key & """ " & valArg & " /t REG_SZ /d """ & data.Replace("""", "\""") & """ /f")
            psi.UseShellExecute = False
            psi.CreateNoWindow = True
            Using p = Process.Start(psi)
                p?.WaitForExit()
            End Using
        End Sub

    End Module

End Namespace
