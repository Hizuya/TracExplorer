#region GPL Licence
/**********************************************************************
 TracExplorer - Trac Integration for Visual Studio and TortoiseSvn
 Copyright (C) 2008 Jan Linnenkohl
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

namespace TracExplorer.TSVNTrac
{
    partial class TicketSelector : Form
    {
        private readonly TracEnvironment environment;
        private readonly string windowSettingsPath;
        private List<Ticket> _ticketsAffected = new List<Ticket>();

        internal TicketSelector(TracEnvironment environment, ServerDetails serverDetails,
            TicketQueryDefinition ticketDefinition, Selection selection) : this(environment)
        {
            ticketView.ConfigureColumnSettings(environment.SettingsPath(UiSettingsPaths.TicketListColumnsPath));
            ticketView.ServerDetails = serverDetails;
            ticketView.TicketDefinition = ticketDefinition;
            ticketView.TracConnect = environment.UsesServerAuthentication
                ? new BrowserConnect()
                : new BrowserConnect(url => MessageBox.Show(this, url, Text));
            ticketView.SelectionItems = selection.Items;
            Shown += delegate { ticketView.RunQuery(); };
        }

        public IEnumerable<Ticket> TicketsFixed
        {
            get { return _ticketsAffected; }
        }

        public TicketSelector() : this(TracEnvironment.Default) { }

        private TicketSelector(TracEnvironment environment)
        {
            this.environment = environment;
            if (environment.SettingsDirectory != null)
                windowSettingsPath = environment.SettingsPath(UiSettingsPaths.TicketListWindowPath);
            InitializeComponent();
            Icon = TracExplorer.Common.TracExplorerIcon.Value;
            DoubleBuffered = true;
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            UpdateButtonWidths();
        }

        private void UpdateButtonWidths()
        {
            if (okButton == null || cancelButton == null || buttonPanel == null)
                return;

            int gap = DialogLayout.Scale(this, 8);
            int edge = DialogLayout.Scale(this, 12);
            Size size = DialogLayout.ButtonSize(this);
            buttonPanel.Padding = new Padding(0, edge + 2, edge, edge);
            foreach (Button button in new[] { cancelButton, okButton })
            {
                button.AutoSize = false;
                button.FlatStyle = FlatStyle.System;
                button.Margin = new Padding(gap, 0, 0, 0);
                button.MinimumSize = Size.Empty;
                button.Size = size;
            }
        }

        private void okButton_Click(object sender, EventArgs e)
        {
            _ticketsAffected = ticketView.SelectedTickets(); 
            
        }

        private void MyIssuesForm_Load(object sender, EventArgs e)
        {
            UpdateButtonWidths();
            if (windowSettingsPath == null) TicketSelectorPlacement.Restore(this);
            else TicketListPlacement.Restore(this, windowSettingsPath);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            base.OnFormClosing(e);
            if (!e.Cancel)
            {
                ticketView.SaveColumnSettings();
                if (windowSettingsPath == null) TicketSelectorPlacement.Save(this);
                else TicketListPlacement.Save(this, windowSettingsPath);
            }
        }
    }
    internal sealed class BufferedButtonPanel : FlowLayoutPanel
    {
        public BufferedButtonPanel()
        {
            DoubleBuffered = true;
            SetStyle(ControlStyles.ResizeRedraw, true);
        }


    }

}
