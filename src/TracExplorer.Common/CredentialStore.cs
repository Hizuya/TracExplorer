using System;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Text;

namespace TracExplorer.Common
{
    // Generic credentials are scoped to the current Windows user.
    internal static class CredentialStore
    {
        private const int Generic = 1;
        private const int LocalMachine = 2;
        private const int NotFound = 1168;
        private const string Prefix = "TracExplorer - ";

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct Credential
        {
            public int Flags, Type;
            public string TargetName, Comment;
            public System.Runtime.InteropServices.ComTypes.FILETIME LastWritten;
            public int CredentialBlobSize;
            public IntPtr CredentialBlob;
            public int Persist, AttributeCount;
            public IntPtr Attributes;
            public string TargetAlias, UserName;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredReadW")]
        private static extern bool CredRead(string target, int type, int flags, out IntPtr credential);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredWriteW")]
        private static extern bool CredWrite(ref Credential credential, int flags);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "CredDeleteW")]
        private static extern bool CredDelete(string target, int type, int flags);
        [DllImport("advapi32.dll")]
        private static extern void CredFree(IntPtr buffer);

        private static string Target(string server)
        {
            if (String.IsNullOrEmpty(server)) throw new ArgumentException(TracExplorer.Common.CommonResources.GetString("ArgumentException_ServerUrlRequired"));
            string target = Prefix + server;
            if (target.Length > 32767) throw new ArgumentException(TracExplorer.Common.CommonResources.GetString("ArgumentException_CredentialServerUrlTooLong"));
            return target;
        }

        internal static bool TryRead(string server, out string username, out string password)
        {
            username = null;
            password = null;
            IntPtr ptr;
            if (!CredRead(Target(server), Generic, 0, out ptr))
            {
                int error = Marshal.GetLastWin32Error();
                if (error == NotFound) return false;
                throw new Win32Exception(error, TracExplorer.Common.CommonResources.GetString("Win32Exception_CredentialReadFailed"));
            }
            try
            {
                Credential value = (Credential)Marshal.PtrToStructure(ptr, typeof(Credential));
                username = value.UserName;
                byte[] bytes = new byte[value.CredentialBlobSize];
                try
                {
                    if (bytes.Length != 0) Marshal.Copy(value.CredentialBlob, bytes, 0, bytes.Length);
                    password = Encoding.Unicode.GetString(bytes);
                }
                finally { Array.Clear(bytes, 0, bytes.Length); }
                return true;
            }
            finally { CredFree(ptr); }
        }

        internal static void Write(string server, string username, string password)
        {
            byte[] bytes = Encoding.Unicode.GetBytes(password ?? "");
            if (bytes.Length > 2560) throw new ArgumentException(TracExplorer.Common.CommonResources.GetString("ArgumentException_CredentialPasswordTooLong"));
            IntPtr blob = IntPtr.Zero;
            try
            {
                if (bytes.Length != 0)
                {
                    blob = Marshal.AllocCoTaskMem(bytes.Length);
                    Marshal.Copy(bytes, 0, blob, bytes.Length);
                }
                Credential value = new Credential
                {
                    Type = Generic, TargetName = Target(server), UserName = username,
                    CredentialBlob = blob, CredentialBlobSize = bytes.Length, Persist = LocalMachine
                };
                if (!CredWrite(ref value, 0))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), TracExplorer.Common.CommonResources.GetString("Win32Exception_CredentialSaveFailed"));
            }
            finally
            {
                Array.Clear(bytes, 0, bytes.Length);
                if (blob != IntPtr.Zero)
                {
                    for (int i = 0; i < bytes.Length; i++) Marshal.WriteByte(blob, i, 0);
                    Marshal.FreeCoTaskMem(blob);
                }
            }
        }

        internal static void Delete(string server)
        {
            if (String.IsNullOrEmpty(server)) return;
            if (!CredDelete(Target(server), Generic, 0))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != NotFound) throw new Win32Exception(error, TracExplorer.Common.CommonResources.GetString("Win32Exception_CredentialDeleteFailed"));
            }
        }
    }
}