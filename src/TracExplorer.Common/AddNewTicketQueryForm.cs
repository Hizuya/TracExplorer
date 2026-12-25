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
using TracExplorer.Common;

namespace TracExplorer.Common
{
    public partial class AddNewTicketQueryForm : Form
    {
        private ITracConnect _tracConnect;
        private TicketQueryDefinition _ticketDefinition;

        #region Public Properties
        public TicketQueryDefinition TicketDefinition
        {
            get { return _ticketDefinition; }
            set { _ticketDefinition = value; }
        }
        
        public ITracConnect TracConnect
        {
            get { return _tracConnect; }
            set { _tracConnect = value; }
        }

        public string TicketQueryName
        {
            get { return txtName.Text; }
            set { txtName.Text = value; }
        }

        public string TicketQueryFilter
        {
            get { return txtFilter.Text; }
            set { txtFilter.Text = value; }
        }
        #endregion

        public AddNewTicketQueryForm(ITracConnect tracConnect)
        {
            this.TracConnect = tracConnect;
            InitializeComponent();
            Icon = TracExplorer.Common.TracExplorerIcon.Value;
        }

        public AddNewTicketQueryForm(ITracConnect tracConnect, TicketQueryDefinition ticketDefinition)
        {
            this.TicketDefinition = ticketDefinition;
            this.TracConnect = tracConnect;
            InitializeComponent();
            Icon = TracExplorer.Common.TracExplorerIcon.Value;

            this.TicketQueryFilter = this.TicketDefinition.Filter;
            this.TicketQueryName = this.TicketDefinition.Name;
            
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            LayoutForSystemFont();
        }

        private void LayoutForSystemFont()
        {
            int gap = Math.Max(6, Font.Height / 2);
            int edge = Math.Max(errorProvider1.Icon.Width + gap, Math.Max(12, Font.Height));
            int buttonGap = Math.Max(8, Font.Height / 2);
            // GDI+ label text starts slightly inside the label's bounds.
            int inputLeft = edge + Math.Max(1, Font.Height / 6);
            Size buttonSize = Gui.Wizard.Wizard.GetNavigationButtonSize(Font);

            SuspendLayout();
            label1.Location = new Point(edge, edge);
            txtName.Location = new Point(inputLeft, label1.Bottom + gap);
            txtName.Width = ClientSize.Width - edge - inputLeft;
            label2.Location = new Point(edge, txtName.Bottom + gap * 2);
            lnkFilterHelp.Location = new Point(txtName.Right - lnkFilterHelp.PreferredWidth, label2.Top);
            txtFilter.Location = new Point(inputLeft, Math.Max(label2.Bottom, lnkFilterHelp.Bottom) + gap);
            txtFilter.Width = txtName.Width;
            errorProvider1.BlinkStyle = ErrorBlinkStyle.NeverBlink;
            errorProvider1.SetIconAlignment(txtName, ErrorIconAlignment.MiddleLeft);
            errorProvider1.SetIconAlignment(txtFilter, ErrorIconAlignment.MiddleLeft);

            btnOk.FlatStyle = btnCancel.FlatStyle = FlatStyle.System;
            btnOk.Size = btnCancel.Size = buttonSize;
            btnCancel.Location = new Point(ClientSize.Width - edge - buttonSize.Width, txtFilter.Bottom + gap * 2);
            btnOk.Location = new Point(btnCancel.Left - buttonGap - buttonSize.Width, btnCancel.Top);
            ClientSize = new Size(ClientSize.Width, btnCancel.Bottom + edge);
            ResumeLayout(false);

            int minimumClientWidth = Math.Max(320, edge * 2 + buttonSize.Width * 2 + buttonGap);
            Size frameSize = new Size(Width - ClientSize.Width, Height - ClientSize.Height);
            MaximumSize = new Size(SystemInformation.MaxWindowTrackSize.Width, Height);
            MinimumSize = new Size(minimumClientWidth + frameSize.Width, Height);
        }
        private void lnkFilterHelp_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            try
            {
                if (TracConnect != null)
                    TracConnect.OpenBrowser("https://trac.edgewall.org/wiki/TracQuery#QueryLanguage");
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, ex.Message);
            }
        }

        private void btnOk_Click(object sender, EventArgs e)
        {
            if (!IsValid())
                return;

            if (_ticketDefinition == null)
            {
                _ticketDefinition = new TicketQueryDefinition();
            }
            this.TicketDefinition.Filter = this.TicketQueryFilter;
            this.TicketDefinition.Name = this.TicketQueryName;

            this.DialogResult = DialogResult.OK;
        }

        private bool IsValid()
        {
            bool missingName = String.IsNullOrWhiteSpace(txtName.Text);
            bool missingFilter = String.IsNullOrWhiteSpace(txtFilter.Text);
            FieldValidation.SetError(errorProvider1, txtName, label1,
                missingName ? CommonResources.GetString("Validation_InvalidQueryName") : "", CommonResources.GetString("Label_QueryName"));
            FieldValidation.SetError(errorProvider1, txtFilter, label2,
                missingFilter ? CommonResources.GetString("Validation_InvalidQueryFilter") : "", CommonResources.GetString("Label_QueryFilter"));
            if (missingName || missingFilter)
                (missingName ? txtName : txtFilter).Select();
            return !missingName && !missingFilter;
        }
    }
}
