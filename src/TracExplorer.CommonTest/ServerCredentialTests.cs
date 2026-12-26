using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Reflection;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Threading;
using System.Windows.Forms;
using System.Xml.Serialization;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using TracExplorer.Common;

namespace TracExplorer.CommonTest
{
    [TestClass]
    public class ServerCredentialTests
    {
        private const BindingFlags PrivateInstance = BindingFlags.Instance | BindingFlags.NonPublic;

        private static void AssertMissing(string server)
        {
            try
            {
                var ignored = new ServerDetails(server) { RequiredAuthentication = AuthenticationTypes.BasicAuthentication }.Password;
                Assert.Fail("Expected the credential to be absent.");
            }
            catch (InvalidOperationException) { }
        }

        [TestMethod]
        public void LegacyCredentialsMigrateAndFollowServerChanges()
        {
            var pathField = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-tests-" + Guid.NewGuid().ToString("N"));
            string config = Path.Combine(directory, "servers.xml");
            string suffix = Guid.NewGuid().ToString("N");
            string first = "https://example.invalid/" + suffix + "/";
            string second = first + "renamed/";
            Directory.CreateDirectory(directory);
            object oldPath = pathField.GetValue(null);
            try
            {
                pathField.SetValue(null, config);
                var root = new CommonRoot();
                root.Servers.Add(new ServerDetails(first, "user", "legacy-password"));
                using (var file = File.Create(config)) new XmlSerializer(typeof(CommonRoot)).Serialize(file, root);

                var migrated = CommonRoot.ReadLatest();
                Assert.AreEqual("legacy-password", migrated.Servers[0].Password);
                Assert.IsNull(migrated.Servers[0].EncryptPassword);
                Assert.IsFalse(File.ReadAllText(config).Contains("<EncryptPassword>"));

                var edited = new ServerDetails(second, "user", "changed-password");
                CommonRoot.SaveServer(first, edited);
                Assert.AreEqual("changed-password", CommonRoot.ReadLatest().Servers[0].Password);
                AssertMissing(first);

                CommonRoot.SaveServer(second, new ServerDetails(second));
                AssertMissing(second);
                CommonRoot.DeleteServer(second);
            }
            finally
            {
                var store = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.CredentialStore");
                var delete = store.GetMethod("Delete", BindingFlags.Static | BindingFlags.NonPublic);
                try { delete.Invoke(null, new object[] { first }); }
                finally
                {
                    try { delete.Invoke(null, new object[] { second }); }
                    finally { pathField.SetValue(null, oldPath); Directory.Delete(directory, true); }
                }
            }
        }

        private static object CreateAttempt(ServerDetails server)
        {
            var type = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.AuthenticationAttempt");
            return Activator.CreateInstance(type, BindingFlags.Instance | BindingFlags.NonPublic,
                null, new object[] { server }, null);
        }

        private static ServerDetails AttemptServer(object attempt)
        {
            return (ServerDetails)attempt.GetType().GetField("Server", BindingFlags.Instance | BindingFlags.NonPublic).GetValue(attempt);
        }

        private static bool SaveAttempt(object attempt)
        {
            attempt.GetType().GetField("Changed", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(attempt, true);
            return (bool)attempt.GetType().GetMethod("SaveAfterSuccess", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(attempt, null);
        }

        [TestMethod]
        public void SuccessfulAuthenticationPreservesQueriesAndRejectsStaleChanges()
        {
            var field = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-auth-" + Guid.NewGuid().ToString("N"));
            string server = "https://example.invalid/" + Guid.NewGuid().ToString("N") + "/";
            object previous = field.GetValue(null);
            Directory.CreateDirectory(directory);
            try
            {
                field.SetValue(null, Path.Combine(directory, "settings.xml"));
                CommonRoot.SaveServer(null, new ServerDetails(server, "first", "first-password"));
                var attempt = CreateAttempt(CommonRoot.ReadLatest().Servers[0]);
                AttemptServer(attempt).Username = "second";
                AttemptServer(attempt).Password = "second-password";
                bool found;
                CommonRoot.ChangeQuery(server, null, new TicketQueryDefinition("added", "status=new"), out found);
                Assert.IsTrue(SaveAttempt(attempt));
                var saved = CommonRoot.ReadLatest().Servers[0];
                Assert.AreEqual("second", saved.Username);
                Assert.AreEqual("second-password", saved.Password);
                Assert.AreEqual(1, saved.TicketQueries.Count);

                var stale = CreateAttempt(saved);
                AttemptServer(stale).Username = "stale";
                AttemptServer(stale).Password = "stale-password";
                CommonRoot.SaveServer(server, new ServerDetails(server, "newer", "newer-password"));
                Assert.IsFalse(SaveAttempt(stale));
                saved = CommonRoot.ReadLatest().Servers[0];
                Assert.AreEqual("newer", saved.Username);
                Assert.AreEqual("newer-password", saved.Password);

                var passwordStale = CreateAttempt(saved);
                AttemptServer(passwordStale).Password = "candidate-password";
                CommonRoot.SaveServer(server, new ServerDetails(server, "newer", "changed-elsewhere"));
                Assert.IsFalse(SaveAttempt(passwordStale));
                Assert.AreEqual("changed-elsewhere", CommonRoot.ReadLatest().Servers[0].Password);

                var certificateServer = new ServerDetails(server) { RequiredAuthentication = AuthenticationTypes.ClientCertAuthentication,
                    Username = "original subject", CertificateThumbprint = "old" };
                CommonRoot.SaveServer(server, certificateServer);
                var certAttempt = CreateAttempt(CommonRoot.ReadLatest().Servers[0]);
                AttemptServer(certAttempt).CertificateThumbprint = "new";
                Assert.IsTrue(SaveAttempt(certAttempt));
                saved = CommonRoot.ReadLatest().Servers[0];
                Assert.AreEqual("new", saved.CertificateThumbprint);
                Assert.AreEqual("original subject", saved.Username);
                Assert.AreEqual(1, saved.TicketQueries.Count);
                CommonRoot.DeleteServer(server);
            }
            finally
            {
                var store = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.CredentialStore");
                try { store.GetMethod("Delete", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { server }); }
                finally { field.SetValue(null, previous); Directory.Delete(directory, true); }
            }
        }

        [TestMethod]
        public void UnreadableLegacyPasswordCanBeReplacedAfterAuthentication()
        {
            var field = typeof(CommonRoot).GetField("configPathOverride", BindingFlags.Static | BindingFlags.NonPublic);
            string directory = Path.Combine(Path.GetTempPath(), "TracExplorer-auth-" + Guid.NewGuid().ToString("N"));
            string server = "https://example.invalid/" + Guid.NewGuid().ToString("N") + "/";
            string config = Path.Combine(directory, "settings.xml");
            object previous = field.GetValue(null);
            Directory.CreateDirectory(directory);
            try
            {
                field.SetValue(null, config);
                var legacy = new ServerDetails(server) { RequiredAuthentication = AuthenticationTypes.BasicAuthentication,
                    Username = "user", EncryptPassword = new byte[] { 1, 2, 3 } };
                var root = new CommonRoot();
                root.Servers.Add(legacy);
                using (var file = File.Create(config)) new XmlSerializer(typeof(CommonRoot)).Serialize(file, root);
                var attempt = CreateAttempt(legacy);
                AttemptServer(attempt).Password = "replacement";
                Assert.IsTrue(SaveAttempt(attempt));
                Assert.AreEqual("replacement", CommonRoot.ReadLatest().Servers[0].Password);
                CommonRoot.DeleteServer(server);
            }
            finally
            {
                var store = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.CredentialStore");
                try { store.GetMethod("Delete", BindingFlags.Static | BindingFlags.NonPublic).Invoke(null, new object[] { server }); }
                finally { field.SetValue(null, previous); Directory.Delete(directory, true); }
            }
        }

        [TestMethod]
        public void CancelledBasicPromptDoesNotSaveAndPromptsAreExclusive()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    string server = "https://example.invalid/" + Guid.NewGuid().ToString("N") + "/";
                    var source = new ServerDetails(server) { RequiredAuthentication = AuthenticationTypes.BasicAuthentication, Username = "user" };
                    var first = CreateAttempt(source);
                    var second = CreateAttempt(source);
                    var type = first.GetType();
                    var flags = BindingFlags.Instance | BindingFlags.NonPublic;
                    var enter = type.GetMethod("EnterPrompt", flags);
                    var leave = type.GetMethod("LeavePrompt", flags);
                    Assert.IsTrue((bool)enter.Invoke(first, null));
                    try { Assert.IsFalse((bool)enter.Invoke(second, null)); }
                    finally { leave.Invoke(first, null); }

                    using (var timer = new System.Windows.Forms.Timer { Interval = 50 })
                    {
                        timer.Tick += delegate
                        {
                            foreach (Form form in Application.OpenForms)
                            {
                                if (form.Text == CommonResources.GetString("Title_TracAuthentication"))
                                {
                                    timer.Stop();
                                    try
                                    {
                                        var confirm = (Button)form.AcceptButton;
                                        Assert.IsTrue(confirm.Enabled);
                                        confirm.PerformClick();
                                        Assert.AreEqual(DialogResult.None, form.DialogResult);
                                        var password = (TextBox)form.ActiveControl;
                                        Assert.IsTrue(password.UseSystemPasswordChar);
                                        Assert.AreEqual(CommonResources.GetString("Validation_PasswordRequired"), password.AccessibleDescription);
                                    }
                                    catch (Exception ex) { failure = ex; }
                                    finally
                                    {
                                        form.DialogResult = DialogResult.Cancel;
                                        form.Close();
                                    }
                                    break;
                                }
                            }
                        };
                        timer.Start();
                        var prompt = type.GetMethod("Prompt", flags, null, new[] { typeof(IWin32Window) }, null);
                        Assert.IsFalse((bool)prompt.Invoke(first, new object[] { null }));
                    }
                    Assert.IsFalse((bool)type.GetField("Changed", flags).GetValue(first));
                    AssertMissing(server);
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }

        [TestMethod]
        public void CertificateSelectionAndLookupUseTimeAndPrivateKeyWithoutTrustValidation()
        {
            var type = typeof(CommonRoot).Assembly.GetType("TracExplorer.Common.AuthenticationAttempt");
            var flags = BindingFlags.Static | BindingFlags.NonPublic;
            var usableMethod = type.GetMethod("UsableCertificates", flags);
            var findMethod = type.GetMethod("FindUsableCertificate", flags);
            string subject = "TracExplorer-test-" + Guid.NewGuid().ToString("N");
            using (var key = new RSACng(2048))
            {
                var request = new CertificateRequest("CN=" + subject, key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
                using (var valid = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-2), DateTimeOffset.UtcNow.AddDays(2)))
                using (var expired = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-4), DateTimeOffset.UtcNow.AddDays(-2)))
                using (var publicOnly = new X509Certificate2(valid.RawData))
                {
                    Assert.IsFalse(valid.Verify(), "The self-signed test certificate must not be trusted.");
                    var certificates = new X509Certificate2Collection();
                    certificates.Add(valid);
                    certificates.Add(expired);
                    certificates.Add(publicOnly);
                    DateTime now = DateTime.Now;
                    var usable = (X509Certificate2Collection)usableMethod.Invoke(null, new object[] { certificates, now });
                    Assert.AreEqual(1, usable.Count);
                    Assert.AreEqual(valid.Thumbprint, usable[0].Thumbprint);

                    var server = new ServerDetails("https://example.invalid/") {
                        RequiredAuthentication = AuthenticationTypes.ClientCertAuthentication, Username = subject };
                    var bySubject = (X509Certificate2)findMethod.Invoke(null, new object[] { certificates, server, now });
                    Assert.IsNotNull(bySubject);
                    Assert.AreEqual(valid.Thumbprint, bySubject.Thumbprint);
                    server.CertificateThumbprint = valid.Thumbprint;
                    var byThumbprint = (X509Certificate2)findMethod.Invoke(null, new object[] { certificates, server, now });
                    Assert.IsNotNull(byThumbprint);
                    Assert.AreEqual(valid.Thumbprint, byThumbprint.Thumbprint);
                    server.CertificateThumbprint = expired.Thumbprint;
                    Assert.IsNull(findMethod.Invoke(null, new object[] { certificates, server, now }));
                }
            }
        }

        private static void AssertServerLayout(AddNewServerForm form)
        {
            var type = typeof(AddNewServerForm);
            var wizard = (Gui.Wizard.Wizard)type.GetField("wizard1", PrivateInstance).GetValue(form);
            foreach (var pair in new[] { new[] { "label1", "txtServer" }, new[] { "label2", "txtUsername" }, new[] { "label3", "txtPassword" } })
            {
                var label = (Control)type.GetField(pair[0], PrivateInstance).GetValue(form);
                var input = (Control)type.GetField(pair[1], PrivateInstance).GetValue(form);
                Assert.IsTrue(label.Bottom < input.Top, pair[0] + " overlaps its input");
                Assert.AreEqual(SystemFonts.MessageBoxFont.FontFamily.Name, input.Font.FontFamily.Name);
            }
            var authenticationOptions = new[] { "rdoAuth_None", "rdoAuth_Integrated", "rdoAuth_Basic", "rdoAuth_ClientCert" };
            for (int i = 1; i < authenticationOptions.Length; i++)
            {
                var above = (Control)type.GetField(authenticationOptions[i - 1], PrivateInstance).GetValue(form);
                var below = (Control)type.GetField(authenticationOptions[i], PrivateInstance).GetValue(form);
                Assert.AreEqual(DialogLayout.Scale(form, 4), below.Top - above.Bottom);
            }
            var page = (Control)type.GetField("wizardPage1", PrivateInstance).GetValue(form);
            var url = (TextBox)type.GetField("txtServer", PrivateInstance).GetValue(form);
            var urlLabel = (Label)type.GetField("label1", PrivateInstance).GetValue(form);
            int edge = DialogLayout.Scale(form, 12);
            Assert.IsTrue(url.Visible, "The server URL input must be visible.");
            Assert.AreEqual(edge, urlLabel.Left);
            Assert.AreEqual(edge, urlLabel.Top);
            Assert.AreEqual(edge, url.Left);
            Assert.AreEqual(edge, page.ClientSize.Width - url.Right);
            Assert.IsTrue(url.Width > 0, "The server URL input must have a positive width.");
            var buttons = wizard.Controls.Find("pnlButtons", false)[0];
            foreach (Control button in buttons.Controls)
            {
                if (!(button is Button)) continue;
                Assert.AreEqual(new Size(DialogLayout.Scale(form, 80), DialogLayout.Scale(form, 24)), button.Size);
                Assert.IsTrue(button.Bottom <= buttons.ClientSize.Height);
            }
        }

        [TestMethod]
        public void ServerFormValidatesEachAuthenticationMode()
        {
            Exception failure = null;
            var thread = new Thread(delegate()
            {
                try
                {
                    using (var form = new AddNewServerForm())
                    {
                        form.Show();
                        Application.DoEvents();
                        var wizard = (Gui.Wizard.Wizard)typeof(AddNewServerForm).GetField("wizard1", PrivateInstance).GetValue(form);
                        AssertServerLayout(form);
                        var url = (TextBox)typeof(AddNewServerForm).GetField("txtServer", PrivateInstance).GetValue(form);
                        var user = (TextBox)typeof(AddNewServerForm).GetField("txtUsername", PrivateInstance).GetValue(form);
                        var password = (TextBox)typeof(AddNewServerForm).GetField("txtPassword", PrivateInstance).GetValue(form);
                        var basic = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_Basic", PrivateInstance).GetValue(form);
                        var cert = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_ClientCert", PrivateInstance).GetValue(form);
                        var none = (RadioButton)typeof(AddNewServerForm).GetField("rdoAuth_None", PrivateInstance).GetValue(form);
                        var page = (Gui.Wizard.WizardPage)typeof(AddNewServerForm).GetField("wizardPage1", PrivateInstance).GetValue(form);
                        var selectCertificate = (Button)typeof(AddNewServerForm).GetField("selectCertificate", PrivateInstance).GetValue(form);
                        Assert.IsTrue(wizard.NextEnabled);
                        Assert.AreEqual("", FieldValidation.GetError(url));
                        wizard.Next();
                        Assert.IsTrue(page.Visible);
                        Assert.AreEqual(CommonResources.GetString("Validation_ServerUrlRequired"), FieldValidation.GetError(url));

                        url.Text = "https://example.invalid/";
                        Assert.AreEqual(AuthenticationTypes.None, form.SelectedAuthType());
                        Assert.AreEqual("", FieldValidation.GetError(url));
                        basic.Checked = true;
                        Assert.IsTrue(wizard.NextEnabled);
                        wizard.Next();
                        Assert.IsTrue(page.Visible);
                        Assert.AreEqual(CommonResources.GetString("Validation_UsernameRequired"), FieldValidation.GetError(user));
                        Assert.AreEqual(CommonResources.GetString("Validation_PasswordRequired"), FieldValidation.GetError(password));
                        user.Text = "user";
                        password.Text = "password";
                        Assert.AreEqual(1, page.OnCloseFromNext(wizard));
                        Assert.AreEqual("", FieldValidation.GetError(user));
                        Assert.AreEqual("", FieldValidation.GetError(password));

                        cert.Checked = true;
                        Assert.IsFalse(password.Visible, "The password field is hidden for certificate authentication.");
                        Assert.IsTrue(wizard.NextEnabled);
                        wizard.Next();
                        Assert.IsTrue(page.Visible);
                        Assert.AreEqual(CommonResources.GetString("Validation_CertificateRequired"), FieldValidation.GetError(selectCertificate));

                        none.Checked = true;
                        Assert.AreEqual("", FieldValidation.GetError(selectCertificate));
                        url.Text = "https://user:secret@example.invalid/";
                        wizard.Next();
                        Assert.IsTrue(page.Visible);
                        Assert.AreEqual(CommonResources.GetString("Validation_ServerUrlExtraParts"), FieldValidation.GetError(url));
                        url.Text = "https://example.invalid/trac/login/xmlrpc";
                        wizard.Next();
                        Assert.IsTrue(page.Visible, "An XML-RPC endpoint must not reach the connection check.");
                        Assert.AreEqual(CommonResources.GetString("Message_ServerUrlPath"), FieldValidation.GetError(url));
                        var icon = page.Controls.OfType<PictureBox>().Single(control => control.Visible);
                        Assert.AreEqual(url.Right, icon.Left + icon.Width / 2);
                        Assert.AreEqual(url.Top, icon.Top + icon.Height / 2);
                        form.Close();
                    }
                    using (var form = new AddNewServerForm(new ServerDetails("https://example.invalid/", "existing", "saved")))
                    {
                        form.Show();
                        Application.DoEvents();
                        var wizard = (Gui.Wizard.Wizard)typeof(AddNewServerForm).GetField("wizard1", PrivateInstance).GetValue(form);
                        AssertServerLayout(form);
                        Assert.IsTrue(wizard.NextEnabled, "An unchanged saved Basic credential should be valid.");
                        form.Close();
                    }
                }
                catch (Exception ex) { failure = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            if (failure != null) Assert.Fail(failure.ToString());
        }
    }
}