using System;
using System.Collections.Generic;
using System.Drawing;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Security.Cryptography.X509Certificates;
using System.Windows.Forms;

namespace TracExplorer.Common
{
    // One tentative set of authentication details for one or more requests.
    internal sealed class AuthenticationAttempt
    {
        private static readonly HashSet<string> activePrompts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        internal readonly ServerDetails Original;
        internal readonly ServerDetails Server;
        internal string OriginalPassword;
        internal bool HadPassword;
        internal bool Changed;
        private Mutex promptMutex;

        internal AuthenticationAttempt(ServerDetails source) : this(source, true) { }

        internal AuthenticationAttempt(ServerDetails source, bool useCredentials)
        {
            Original = Copy(source);
            Server = Copy(source);
            if (useCredentials && source.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
            {
                string password = null;
                try { password = source.Password; HadPassword = true; }
                catch (InvalidOperationException) { HadPassword = false; }
                catch (CryptographicException) { HadPassword = false; }
                OriginalPassword = password;
                if (HadPassword) Server.Password = password;
            }
        }

        internal static ServerDetails Copy(ServerDetails value)
        {
            return new ServerDetails(value.Server)
            {
                Credentials = value.Credentials,
                RequiredAuthentication = value.RequiredAuthentication,
                Username = value.Username,
                CertificateThumbprint = value.CertificateThumbprint,
                ClientCertificate = value.ClientCertificate,
                EncryptPassword = value.EncryptPassword == null ? null : (byte[])value.EncryptPassword.Clone()
            };
        }

        internal static X509Certificate2Collection UsableCertificates(X509Certificate2Collection certificates, DateTime now)
        {
            var usable = new X509Certificate2Collection();
            foreach (X509Certificate2 certificate in certificates.Find(X509FindType.FindByTimeValid, now, false))
                if (certificate.HasPrivateKey) usable.Add(certificate);
            return usable;
        }

        internal static X509Certificate2 FindUsableCertificate(X509Certificate2Collection certificates, ServerDetails server, DateTime now)
        {
            X509Certificate2Collection usable = UsableCertificates(certificates, now);
            X509Certificate2Collection matches;
            if (!String.IsNullOrEmpty(server.CertificateThumbprint))
                matches = usable.Find(X509FindType.FindByThumbprint, server.CertificateThumbprint, false);
            else if (!String.IsNullOrWhiteSpace(server.Username))
                matches = usable.Find(X509FindType.FindBySubjectName, server.Username, false);
            else return null;
            return matches.Count == 1 ? matches[0] : null;
        }

        internal static X509Certificate2 FindCertificate(ServerDetails server)
        {
            using (var store = new X509Store(StoreName.My, StoreLocation.CurrentUser))
            {
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                return FindUsableCertificate(store.Certificates, server, DateTime.Now);
            }
        }

        internal static X509Certificate2 SelectCertificate(IWin32Window owner)
        {
            using (var store = new X509Store(StoreName.My, StoreLocation.CurrentUser))
            {
                store.Open(OpenFlags.ReadOnly | OpenFlags.OpenExistingOnly);
                var candidates = UsableCertificates(store.Certificates, DateTime.Now);
                if (candidates.Count == 0)
                {
                    MessageBox.Show(owner, TracExplorer.Common.CommonResources.GetString("Message_NoValidCertificate"),
                        TracExplorer.Common.CommonResources.GetString("Title_SelectCertificate"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return null;
                }
                IntPtr handle = owner == null ? IntPtr.Zero : owner.Handle;
                var selected = X509Certificate2UI.SelectFromCollection(candidates, TracExplorer.Common.CommonResources.GetString("Title_SelectClientCertificate"),
                    TracExplorer.Common.CommonResources.GetString("Message_SelectClientCertificate"), X509SelectionFlag.SingleSelection, handle);
                return selected.Count == 1 ? selected[0] : null;
            }
        }

        internal bool Prepare(IWin32Window owner)
        {
            if (Server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
                return HadPassword || Prompt(owner);
            if (Server.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication)
            {
                var cert = FindCertificate(Server);
                if (cert == null) return Prompt(owner, TracExplorer.Common.CommonResources.GetString("Message_InvalidClientCertificate"));
                Server.ClientCertificate = cert;
                if (String.IsNullOrEmpty(Server.CertificateThumbprint))
                {
                    Server.CertificateThumbprint = cert.Thumbprint;
                    Changed = true;
                }
            }
            return true;
        }

        private bool EnterPrompt()
        {
            string key = Server.Server ?? "";
            lock (activePrompts) if (!activePrompts.Add(key)) return false;
            try
            {
                byte[] digest;
                using (var hash = SHA256.Create()) digest = hash.ComputeHash(Encoding.UTF8.GetBytes(key.ToUpperInvariant()));
                string name = @"Local\TracExplorer.Authentication." + BitConverter.ToString(digest).Replace("-", "");
                promptMutex = new Mutex(false, name);
                bool acquired;
                try { acquired = promptMutex.WaitOne(0); }
                catch (AbandonedMutexException) { acquired = true; }
                if (acquired) return true;
                promptMutex.Dispose();
                promptMutex = null;
                lock (activePrompts) activePrompts.Remove(key);
                return false;
            }
            catch
            {
                if (promptMutex != null) { promptMutex.Dispose(); promptMutex = null; }
                lock (activePrompts) activePrompts.Remove(key);
                throw;
            }
        }

        private void LeavePrompt()
        {
            try { promptMutex.ReleaseMutex(); }
            finally
            {
                promptMutex.Dispose();
                promptMutex = null;
                lock (activePrompts) activePrompts.Remove(Server.Server ?? "");
            }
        }

        internal bool Prompt(IWin32Window owner)
        {
            return Prompt(owner, null);
        }

        private bool Prompt(IWin32Window owner, string reason)
        {
            if (!EnterPrompt()) return false;
            try
            {
                if (!String.IsNullOrEmpty(reason))
                    MessageBox.Show(owner, reason, TracExplorer.Common.CommonResources.GetString("Title_ClientCertificate"), MessageBoxButtons.OK, MessageBoxIcon.Information);
                return PromptCore(owner);
            }
            finally { LeavePrompt(); }
        }

        private bool PromptCore(IWin32Window owner)
        {
            if (Server.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication)
            {
                var cert = SelectCertificate(owner);
                if (cert == null) return false;
                Server.ClientCertificate = cert;
                Server.CertificateThumbprint = cert.Thumbprint;
                Changed = true;
                return true;
            }
            if (Server.RequiredAuthentication != AuthenticationTypes.BasicAuthentication) return false;
            using (var dialog = new Form())
            using (var errors = new ErrorProvider(dialog) { BlinkStyle = ErrorBlinkStyle.NeverBlink })
            using (var user = new TextBox())
            using (var password = new TextBox())
            using (var ok = new Button())
            using (var cancel = new Button())
            {
                dialog.Icon = TracExplorerIcon.Value;
                dialog.Text = TracExplorer.Common.CommonResources.GetString("Title_TracAuthentication");
                dialog.Font = SystemFonts.MessageBoxFont;
                user.Font = password.Font = ok.Font = cancel.Font = dialog.Font;
                dialog.StartPosition = FormStartPosition.CenterParent;
                dialog.FormBorderStyle = FormBorderStyle.FixedDialog;
                dialog.MaximizeBox = dialog.MinimizeBox = false;
                int gap = Math.Max(6, dialog.Font.Height / 2);
                int edge = Gui.Wizard.Wizard.GetDialogEdge(dialog.Font);
                int inputLeft = edge + Math.Max(1, dialog.Font.Height / 6);
                int buttonGap = Math.Max(8, dialog.Font.Height / 2);
                int width = Math.Max(420, dialog.Font.Height * 25);
                var caption = new Label { Font = dialog.Font, Text = Server.Server, AutoEllipsis = true, Left = edge, Top = edge, Width = width - edge * 2, Height = dialog.Font.Height * 2 };
                var userLabel = new Label { Font = dialog.Font, Text = TracExplorer.Common.CommonResources.GetString("Label_Username"), AutoSize = true, Left = edge, Top = caption.Bottom + gap * 2 };
                user.SetBounds(inputLeft, userLabel.Bottom + gap, width - edge - inputLeft, user.PreferredHeight);
                user.Text = Server.Username ?? "";
                var passwordLabel = new Label { Font = dialog.Font, Text = TracExplorer.Common.CommonResources.GetString("Label_Password"), AutoSize = true, Left = edge, Top = user.Bottom + gap * 2 };
                password.SetBounds(inputLeft, passwordLabel.Bottom + gap, width - edge - inputLeft, password.PreferredHeight);
                password.UseSystemPasswordChar = true;
                Size buttonSize = Gui.Wizard.Wizard.GetNavigationButtonSize(dialog.Font);
                int buttonTop = password.Bottom + gap * 2;
                ok.FlatStyle = cancel.FlatStyle = FlatStyle.System;
                cancel.Text = TracExplorer.Common.CommonResources.GetString("Button_Cancel"); cancel.DialogResult = DialogResult.Cancel;
                cancel.SetBounds(width - edge - buttonSize.Width, buttonTop, buttonSize.Width, buttonSize.Height);
                ok.Text = TracExplorer.Common.CommonResources.GetString("Button_Confirm");
                ok.SetBounds(cancel.Left - buttonGap - buttonSize.Width, buttonTop, buttonSize.Width, buttonSize.Height);
                dialog.ClientSize = new Size(width, cancel.Bottom + edge);
                dialog.Controls.AddRange(new Control[] { caption, userLabel, user, passwordLabel, password, ok, cancel });
                dialog.AcceptButton = ok; dialog.CancelButton = cancel;
                errors.SetIconAlignment(user, ErrorIconAlignment.MiddleLeft);
                errors.SetIconAlignment(password, ErrorIconAlignment.MiddleLeft);
                ok.Click += delegate
                {
                    bool missingUsername = String.IsNullOrWhiteSpace(user.Text);
                    bool missingPassword = password.Text.Length == 0;
                    FieldValidation.SetError(errors, user, userLabel,
                        missingUsername ? CommonResources.GetString("Validation_UsernameRequired") : "", CommonResources.GetString("Label_Username"));
                    FieldValidation.SetError(errors, password, passwordLabel,
                        missingPassword ? CommonResources.GetString("Validation_PasswordRequired") : "", CommonResources.GetString("Label_Password"));
                    if (missingUsername || missingPassword)
                    {
                        (missingUsername ? user : password).Select();
                        return;
                    }

                    dialog.DialogResult = DialogResult.OK;
                };
                if (dialog.ShowDialog(owner) != DialogResult.OK) return false;
                Server.Username = user.Text;
                Server.Password = password.Text;
                Changed = true;
                return true;
            }
        }

        internal bool OfferRetry(IWin32Window owner, Exception error)
        {
            if (Server.RequiredAuthentication != AuthenticationTypes.BasicAuthentication &&
                Server.RequiredAuthentication != AuthenticationTypes.ClientCertAuthentication) return false;
            if (!EnterPrompt()) return false;
            try
            {
                string message = TracExplorer.Common.CommonResources.GetString("Message_RequestFailed") + error.Message +
                    TracExplorer.Common.CommonResources.GetString("Confirm_RetryAuthentication");
                return MessageBox.Show(owner, message, TracExplorer.Common.CommonResources.GetString("Title_TracConnection"), MessageBoxButtons.YesNo, MessageBoxIcon.Warning) == DialogResult.Yes
                    && PromptCore(owner);
            }
            finally { LeavePrompt(); }
        }

        internal bool SaveAfterSuccess()
        {
            if (!Changed) return true;
            bool saved = CommonRoot.SaveAuthenticated(this);
            if (saved)
            {
                Original.Username = Server.Username;
                Original.CertificateThumbprint = Server.CertificateThumbprint;
                Original.EncryptPassword = null;
                if (Server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
                {
                    OriginalPassword = Server.Password;
                    HadPassword = true;
                }
                Changed = false;
            }
            return saved;
        }
    }
}