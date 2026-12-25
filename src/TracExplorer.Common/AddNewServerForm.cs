#region GPL Licence
/**********************************************************************
 TracExplorer - Trac Integration for Visual Studio and TortoiseSvn
 Copyright (C) 2008 Mladen Mihajlovic
 http://tracexplorer.devjavu.com/
 
 This program is free software: you can redistribute it and/or modify
 it under the terms of the GNU General Public License as published by
 the Free Software Foundation, either version 3 of the License, or
 (at your option) any later version.
 
 This program is distributed in the hope that it will be useful,
 but WITHOUT ANY WARRANTY; without even the implied warranty of
 MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
 GNU General Public License for more details.
 
 You should have received a copy of the GNU General Public License
 along with this program.  If not, see <http://www.gnu.org/licenses/>.
**********************************************************************/
#endregion

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.Threading.Tasks;
using System.Net;
using System.Security.Cryptography.X509Certificates;
using TracExplorer.Common;
using System.Xml.Serialization;
using System.IO;

namespace TracExplorer.Common
{
    public partial class AddNewServerForm : Form
    {
        private readonly TracEnvironment environment;
        private ServerDetails _server;
        private bool _editMode = false;
        private string _originalServerName;
        private MemoryStream _memoryStream = new MemoryStream();
        private TextBox certificateName;
        private Button selectCertificate;
        private Label certificateExpiry;
        private X509Certificate2 selectedCertificate;
        private ErrorProvider errors;

        private void InitializeCertificateControls()
        {
            components = new Container();
            errors = new ErrorProvider(components) { ContainerControl = this, BlinkStyle = ErrorBlinkStyle.NeverBlink };
            foreach (Control field in new Control[] { txtServer, txtUsername, txtPassword })
                errors.SetIconAlignment(field, ErrorIconAlignment.MiddleLeft);
            certificateName = new TextBox { ReadOnly = true, Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right };
            selectCertificate = new Button { Text = TracExplorer.Common.CommonResources.GetString("Button_Select"), AutoSize = true, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            certificateExpiry = new Label { AutoSize = true };
            selectCertificate.Click += delegate
            {
                try
                {
                    var cert = AuthenticationAttempt.SelectCertificate(this);
                    if (cert != null) { selectedCertificate = cert; UpdateCertificateDisplay(); ControlChangedEvent(this, EventArgs.Empty); }
                }
                catch (Exception ex) { MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_SelectCertificate"), MessageBoxButtons.OK, MessageBoxIcon.Error); }
            };
            grpBoxAuth.Controls.AddRange(new Control[] { certificateName, selectCertificate, certificateExpiry });
        }

        private void UpdateCertificateDisplay()
        {
            certificateName.Text = selectedCertificate == null ? "" : selectedCertificate.GetNameInfo(X509NameType.SimpleName, false);
            certificateExpiry.Text = selectedCertificate == null ? TracExplorer.Common.CommonResources.GetString("Status_NoCertificateSelected") :
                TracExplorer.Common.CommonResources.GetString("Label_ValidUntil") + selectedCertificate.NotAfter.ToString("d");
        }


        public AddNewServerForm() : this(TracEnvironment.Default, null) { }

        public AddNewServerForm(ServerDetails server) : this(TracEnvironment.Default, server) { }

        internal AddNewServerForm(TracEnvironment environment, ServerDetails server)
        {
            this.environment = environment;
            _editMode = server != null;
            _server = new ServerDetails();
            if (_editMode)
            {
                _originalServerName = server.Server;
                var serializer = new XmlSerializer(typeof(ServerDetails));
                serializer.Serialize(_memoryStream, server);
                _memoryStream.Position = 0;
                _server = (ServerDetails)serializer.Deserialize(_memoryStream);
            }
            _server.Credentials = environment.Credentials;
            InitializeComponent();
            if (_editMode)
            {
                wizardPage2.IsFinishPage = true;
                wizardPage2.CloseFromNext += wizardPage2_CloseFromNext;
            }
            Icon = TracExplorer.Common.TracExplorerIcon.Value;
            InitializeCertificateControls();
            if (!environment.UsesServerAuthentication) rdoAuth_ClientCert.Enabled = false;
        }

        public ServerDetails Result 
        {
          get { return _server; }
          set { _server = value; }
        }

        /// <summary>
        /// Return a <see cref="ServerDetails"/> object filled with the form data.
        /// </summary>
        /// <returns></returns>
        private void UpdateServerDetails()
        {
            string tempServer = txtServer.Text.Trim();

            if (!tempServer.Contains("://"))
                tempServer = "http://" + tempServer;

            if (!tempServer.EndsWith("/"))
                tempServer += "/";
                
            Uri uriServer= new Uri(tempServer);

            if (uriServer.LocalPath.Contains("login/xmlrpc")) //TODO: Put in resource file...
            {
                MessageBox.Show(TracExplorer.Common.CommonResources.GetString("Message_ServerUrlPath"));
            }
            _server.Server = uriServer.ToString();
            _server.RequiredAuthentication = SelectedAuthType();
            if (_server.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication)
            {
                _server.Username = selectedCertificate.GetNameInfo(X509NameType.SimpleName, false);
                _server.CertificateThumbprint = selectedCertificate.Thumbprint;
                _server.ClientCertificate = selectedCertificate;
            }
            else
            {
                _server.Username = txtUsername.Text;
                _server.CertificateThumbprint = null;
                _server.ClientCertificate = null;
            }
            if (_server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
                _server.Password = txtPassword.Text;
            else
                _server.EncryptPassword = null;
        }

        public AuthenticationTypes SelectedAuthType()
        {
            AuthenticationTypes output = AuthenticationTypes.None;

            if (rdoAuth_Basic.Checked)
            {
                output = AuthenticationTypes.BasicAuthentication;
            }
            else if (rdoAuth_Integrated.Checked)
            {
                output = AuthenticationTypes.IntegratedAuthentication;
            }
            else if (rdoAuth_ClientCert.Checked)
            {
                output = AuthenticationTypes.ClientCertAuthentication;
            }
            else if (rdoAuth_None.Checked)
            {
                output = AuthenticationTypes.None;
            }
            else
            {
                throw new ApplicationException(TracExplorer.Common.CommonResources.GetString("ApplicationException_UnknownAuthenticationType"));
            }

            return output;
        }

        /// <summary>
        /// Basically this is the is_valid method. If anything is not valid, the next button is disabled.
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void ControlChangedEvent(object sender, EventArgs e)
        {
            grpBoxAuth.Enabled = rdoAuth_Basic.Checked || rdoAuth_ClientCert.Checked;
            txtPassword.Enabled = rdoAuth_Basic.Checked;
            bool certMode = rdoAuth_ClientCert.Checked;
            txtUsername.Visible = !certMode;
            txtPassword.Visible = label3.Visible = !certMode;
            certificateName.Visible = selectCertificate.Visible = certificateExpiry.Visible = certMode;

            if (errors == null) return;

            ShowAuthenticationErrors(
                rdoAuth_Basic.Checked && String.IsNullOrWhiteSpace(txtUsername.Text) ? errors.GetError(txtUsername) : "",
                rdoAuth_Basic.Checked && txtPassword.Text.Length == 0 ? errors.GetError(txtPassword) : "",
                certMode && selectedCertificate == null ? errors.GetError(selectCertificate) : "");
            if (errors.GetError(txtServer).Length != 0)
                FieldValidation.SetError(errors, txtServer, label1, ServerUrlError(), CommonResources.GetString("Label_TracURL"));
        }

        private void ShowAuthenticationErrors(string username, string password, string certificate)
        {
            FieldValidation.SetError(errors, txtUsername, label2, username, CommonResources.GetString("Label_Username"));
            FieldValidation.SetError(errors, txtPassword, label3, password, CommonResources.GetString("Label_Password"));
            if (rdoAuth_ClientCert.Checked)
                FieldValidation.SetError(errors, selectCertificate, label2, certificate, CommonResources.GetString("Label_Certificate"));
            else
            {
                errors.SetError(selectCertificate, "");
                selectCertificate.AccessibleDescription = "";
            }
        }

        private string ServerUrlError()
        {
            string serverText = txtServer.Text.Trim();
            if (serverText.Length == 0) return CommonResources.GetString("Validation_ServerUrlRequired");
            if (!serverText.Contains("://")) serverText = "http://" + serverText;
            Uri uri;
            if (!Uri.TryCreate(serverText, UriKind.Absolute, out uri) ||
                (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                return CommonResources.GetString("Validation_ServerUrlInvalid");
            if (uri.UserInfo.Length != 0 || uri.Query.Length != 0 || uri.Fragment.Length != 0)
                return CommonResources.GetString("Validation_ServerUrlExtraParts");
            return "";
        }

        private void wizardPage1_ShowFromBack(object sender, EventArgs e)
        {
            ControlChangedEvent(sender, e);
        }

        private void wizardPage1_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            string urlError = ServerUrlError();
            bool missingUsername = rdoAuth_Basic.Checked && String.IsNullOrWhiteSpace(txtUsername.Text);
            bool missingPassword = rdoAuth_Basic.Checked && txtPassword.Text.Length == 0;
            bool missingCertificate = rdoAuth_ClientCert.Checked && selectedCertificate == null;
            FieldValidation.SetError(errors, txtServer, label1, urlError, CommonResources.GetString("Label_TracURL"));
            ShowAuthenticationErrors(
                missingUsername ? CommonResources.GetString("Validation_UsernameRequired") : "",
                missingPassword ? CommonResources.GetString("Validation_PasswordRequired") : "",
                missingCertificate ? CommonResources.GetString("Validation_CertificateRequired") : "");

            if (urlError.Length == 0 && !missingUsername && !missingPassword && !missingCertificate) return;
            e.Page = wizardPage1;
            foreach (Control field in new Control[] { txtServer, txtUsername, txtPassword, selectCertificate })
            {
                if (errors.GetError(field).Length == 0) continue;
                field.Select();
                break;
            }
        }

        private void wizard1_CloseFromCancel(object sender, CancelEventArgs e)
        {
            if (_editMode)
            {
                // Reload values from memory
                XmlSerializer s = new XmlSerializer(typeof(ServerDetails));
                _memoryStream.Position = 0;
                _server = (ServerDetails)s.Deserialize(_memoryStream);
            }
            this.Close();
        }

        /// <summary>
        /// Start the background thread and disable all control while it works
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private async void wizardPage2_ShowFromNext(object sender, EventArgs e)
        {
            this.Cursor = Cursors.WaitCursor;
            wizard1.NextEnabled = wizard1.BackEnabled = wizard1.CancelEnabled = false;
            pictureBox1.Visible = true;

            lblStatus.Text = Properties.Resources.Status_ServerChecking;
            lblError.Text = string.Empty;

            try
            {
                UpdateServerDetails();
                var server = AuthenticationAttempt.Copy(_server);
                await Task.Run(() => environment.Operations.CheckConnection(server));
                if (IsDisposed) return;
                lblStatus.Text = Properties.Resources.Status_ServerCheckSuccess;
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                lblStatus.Text = Properties.Resources.Status_ServerCheckFailure;
                lblError.Text = ex.Message;
            }

            wizard1.BackEnabled = wizard1.CancelEnabled = true;
            wizard1.NextEnabled = ( lblError.Text == string.Empty );

            pictureBox1.Visible = false;
            this.Cursor = Cursors.Default;

        }

        private void wizardPage2_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            if (_editMode) SaveServer(e, wizardPage2);
        }

        private void SaveServer(Gui.Wizard.PageEventArgs e, Gui.Wizard.WizardPage page)
        {
            try
            {
                environment.Configuration.SaveServer(_originalServerName, _server);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_UnableToSaveServer"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                e.Page = page;
            }
        }

        private void LayoutForSystemFont()
        {
            int gap = Math.Max(6, Font.Height / 2);
            int edge = Gui.Wizard.Wizard.GetDialogEdge(Font);
            int inputLeft = edge + Math.Max(1, Font.Height / 6);
            wizard1.SizeNavigationButtons();

            label1.Location = new Point(edge, edge);
            txtServer.Top = label1.Bottom + gap;

            rdoAuth_None.Left = rdoAuth_Integrated.Left = rdoAuth_Basic.Left = rdoAuth_ClientCert.Left = inputLeft;
            grpBoxAuth.Left = inputLeft;
            grpBoxAuth.Width = wizardPage1.ClientSize.Width - edge - inputLeft;
            rdoAuth_None.Top = txtServer.Bottom + gap * 2;
            rdoAuth_Integrated.Top = rdoAuth_None.Bottom + gap;
            rdoAuth_Basic.Top = rdoAuth_Integrated.Bottom + gap;
            rdoAuth_ClientCert.Top = rdoAuth_Basic.Bottom + gap;
            grpBoxAuth.Top = rdoAuth_ClientCert.Bottom + gap * 2;

            label2.Top = Font.Height + gap;
            txtUsername.SetBounds(inputLeft, label2.Bottom + gap, grpBoxAuth.ClientSize.Width - edge - inputLeft, txtUsername.Height);
            label3.Top = txtUsername.Bottom + gap * 2;
            txtPassword.SetBounds(inputLeft, label3.Bottom + gap, txtUsername.Width, txtPassword.Height);
            grpBoxAuth.Height = txtPassword.Bottom + gap * 2;
            selectCertificate.Size = new Size(Math.Max(selectCertificate.PreferredSize.Width + gap, Font.Height * 5), Math.Max(txtUsername.Height, Font.Height + 8));
            selectCertificate.Location = new Point(grpBoxAuth.ClientSize.Width - selectCertificate.Width - edge, txtUsername.Top);
            certificateName.SetBounds(txtUsername.Left, txtUsername.Top, selectCertificate.Left - txtUsername.Left - gap, txtUsername.Height);
            certificateExpiry.Location = new Point(label3.Left, label3.Top);
            UpdateCertificateDisplay();

            int requiredHeight = grpBoxAuth.Bottom + edge + wizard1.pnlButtons.Height;
            if (ClientSize.Height < requiredHeight)
                ClientSize = new Size(ClientSize.Width, requiredHeight);

            label4.Location = new Point(edge, edge);
            label4.Width = wizardPage3.ClientSize.Width - edge * 2;
            label4.Height = label4.GetPreferredSize(new Size(label4.Width, 0)).Height;
            lstTicketQueries.Location = new Point(inputLeft, label4.Bottom + gap);
            lstTicketQueries.Width = wizardPage3.ClientSize.Width - edge - inputLeft;
            chkSelectAll.Left = inputLeft;
            chkSelectAll.Top = wizardPage3.ClientSize.Height - chkSelectAll.Height - edge;
            lstTicketQueries.Height = Math.Max(Font.Height * 4, chkSelectAll.Top - gap - lstTicketQueries.Top);

            lblStatus.Location = new Point(edge, edge);
            lblError.SetBounds(edge, lblStatus.Bottom + gap, wizardPage2.ClientSize.Width - edge * 2,
                wizardPage2.ClientSize.Height - lblStatus.Bottom - gap - edge);
            pictureBox1.Location = new Point(edge, lblStatus.Bottom + gap);
        }

        private void AddNewServerForm_Load(object sender, EventArgs e)
        {
            LayoutForSystemFont();
            Shown += delegate
            {
                int edge = Gui.Wizard.Wizard.GetDialogEdge(Font);
                int inputLeft = edge + Math.Max(1, Font.Height / 6);
                txtServer.SetBounds(inputLeft, txtServer.Top, wizardPage1.ClientSize.Width - edge - inputLeft, txtServer.Height);
            };
            if (_server != null) 
            {
                if (_editMode) this.Text = Properties.Resources.Title_EditServer;
                txtServer.Text = _server.Server; 
                txtUsername.Text = _server.Username;
                if (environment.UsesServerAuthentication && _server.RequiredAuthentication == AuthenticationTypes.ClientCertAuthentication)
                {
                    try { selectedCertificate = AuthenticationAttempt.FindCertificate(_server); }
                    catch (Exception ex) { MessageBox.Show(this, ex.Message, TracExplorer.Common.CommonResources.GetString("Title_Certificate"), MessageBoxButtons.OK, MessageBoxIcon.Warning); }
                    UpdateCertificateDisplay();
                }
                if (_server.RequiredAuthentication == AuthenticationTypes.BasicAuthentication)
                {
                    try { txtPassword.Text = _server.Password; }
                    catch (Exception ex)
                    {
                        MessageBox.Show(this, TracExplorer.Common.CommonResources.GetString("Message_PasswordReadFailed") + ex.Message,
                            TracExplorer.Common.CommonResources.GetString("Title_CredentialManager"), MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    }
                }
                switch (_server.RequiredAuthentication)
                {
                    case AuthenticationTypes.BasicAuthentication:
                        rdoAuth_Basic.Checked = true;
                        break;
                    case AuthenticationTypes.IntegratedAuthentication:
                        rdoAuth_Integrated.Checked = true;
                        break;
                    case AuthenticationTypes.ClientCertAuthentication:
                        rdoAuth_ClientCert.Checked = true;
                        break;
                    case AuthenticationTypes.None:
                        rdoAuth_None.Checked = true;
                        break;
                }
 
                ControlChangedEvent(this, EventArgs.Empty);
            } 
            else 
            { 
                wizard1.NextEnabled = false; 
            } 
        }


        /// <summary>
        /// Add a list of default query definitions which can be chosen and added to the server node immediately
        /// </summary>
        /// <param name="sender"></param>
        /// <param name="e"></param>
        private void wizardPage3_ShowFromNext(object sender, EventArgs e)
        {
            List<TicketQueryDefinition> queries = new List<TicketQueryDefinition> ();
            
            AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_ActiveTickets"), "status!=closed"));
            AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_ActiveTasks"), "type=task&status!=closed"));
            AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_AllTickets"), "status!=non_existant_status"));
            AddOnlyNewQuery(queries,new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_NewTickets"), "status=new"));
            
            if ( _server.RequiredAuthentication != AuthenticationTypes.None )
            {
                AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_MyActiveTickets"), "status!=closed&owner=" + _server.Username));
                AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_MyActiveTasks"), "type=task&status!=closed&owner=" + _server.Username));
                AddOnlyNewQuery(queries, new TicketQueryDefinition(TracExplorer.Common.CommonResources.GetString("QueryName_TicketsReportedByMe"), "reporter=" + _server.Username));
            }

            // Existing query definitions are managed separately and are preserved on save.
            if (_editMode) label4.Text = TracExplorer.Common.CommonResources.GetString("Label_ExistingQueriesHelp");
            lstTicketQueries.Enabled = !_editMode;
            chkSelectAll.Enabled = !_editMode;
            lstTicketQueries.BeginUpdate();
            lstTicketQueries.Items.Clear();
            lstTicketQueries.Items.AddRange(_server.TicketQueries.ToArray());
             
            for (int i = 0; i < lstTicketQueries.Items.Count; i++)
            {
                lstTicketQueries.SetItemChecked(i,true);
            }
            lstTicketQueries.Items.AddRange(queries.ToArray());
            lstTicketQueries.EndUpdate();
        }

        private void AddOnlyNewQuery(List<TicketQueryDefinition> queries, TicketQueryDefinition newQuery)
        {
            TicketQueryDefinition ticketQuery = _server.TicketQueries.Find(delegate(TicketQueryDefinition obj) { return (obj.Name == newQuery.Name); });

            if (ticketQuery == null)
            {
                queries.Add(newQuery);
            }
        }

        private void wizardPage3_CloseFromNext(object sender, Gui.Wizard.PageEventArgs e)
        {
            // Add selected ticket queries
            _server.TicketQueries.Clear();
            foreach (TicketQueryDefinition query in lstTicketQueries.CheckedItems)
            {
                _server.TicketQueries.Add(query);
            }

            SaveServer(e, wizardPage3);
        }

        private void chkSelectAll_CheckedChanged(object sender, EventArgs e)
        {
            if (chkSelectAll.CheckState == CheckState.Checked)
            {
                for (int i = 0; i < lstTicketQueries.Items.Count; i++)
                {
                    lstTicketQueries.SetItemChecked(i, true);
                }
            }
            else if (chkSelectAll.CheckState == CheckState.Unchecked)
            {
                for (int i = 0; i < lstTicketQueries.Items.Count; i++)
                {
                    lstTicketQueries.SetItemChecked(i, false);
                }
            }
        }

        private void lstTicketQueries_SelectedValueChanged(object sender, EventArgs e)
        {
            int count = 0;

            for (int i = 0; i < lstTicketQueries.Items.Count; i++)
            {
                if (lstTicketQueries.GetItemChecked(i))
                {
                    count++;
                }
            }
            if (count == 0)
            {
                chkSelectAll.CheckState = CheckState.Unchecked;
            }
            else if (count == lstTicketQueries.Items.Count)
            {
                chkSelectAll.CheckState = CheckState.Checked;
            }
            else
            {
                chkSelectAll.CheckState = CheckState.Indeterminate;
            }
        }

        private void rdoAuth_None_CheckedChanged(object sender, EventArgs e)
        {
            ControlChangedEvent(sender, e);
        }

        private void rdoAuth_Integrated_CheckedChanged(object sender, EventArgs e)
        {
            ControlChangedEvent(sender, e);
        }

        private void rdoAuth_Basic_CheckedChanged(object sender, EventArgs e)
        {
            ControlChangedEvent(sender, e);
        }

        private void rdoAuth_ClientCert_CheckedChanged(object sender, EventArgs e)
        {
            ControlChangedEvent(sender, e);
        }
    }
}
