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
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Drawing;

namespace TracExplorer.Common
{
    public class Ticket
    {
        public IDictionary Attributes { get; set; }

        #region Private Variables
        private Bitmap icon;
        private int id;
        private DateTime created;
        private DateTime lastModified;
        private string status;
        private string description;
        private string reporter;
        private string cc;
        private string resolution;
        private string component;
        private string summary;
        private string priority;
        private string keywords;
        private string version;
        private string milestone;
        private string owner;
        private string ticketType;
        private string severity;
        private string selection;
        #endregion

        #region Public Properties
        public Bitmap Icon
        {
            get { return icon; }
            set { icon = value; }
        }

        public int Id
        {
            get { return id; }
            set { id = value; }
        }

        public DateTime Created
        {
            get { return created; }
            set { created = value; }
        }

        public DateTime LastModified
        {
            get { return lastModified; }
            set { lastModified = value; }
        }

        public string Status
        {
            get { return status; }
            set { status = value; }
        }

        public string Description
        {
            get { return description; }
            set { description = value; }
        }

        public string Reporter
        {
            get { return reporter; }
            set { reporter = value; }
        }

        public string CC
        {
            get { return cc; }
            set { cc = value; }
        }

        public string Resolution
        {
            get { return resolution; }
            set { resolution = value; }
        }

        public string Component
        {
            get { return component; }
            set { component = value; }
        }

        public string Summary
        {
            get { return summary; }
            set { summary = value; }
        }

        public string Priority
        {
            get { return priority; }
            set { priority = value; }
        }

        public string Keywords
        {
            get { return keywords; }
            set { keywords = value; }
        }

        public string Version
        {
            get { return version; }
            set { version = value; }
        }

        public string Milestone
        {
            get { return milestone; }
            set { milestone = value; }
        }

        public string Owner
        {
            get { return owner; }
            set { owner = value; }
        }

        public string TicketType
        {
            get { return ticketType; }
            set { ticketType = value; }
        }

        public string Severity
        {
            get { return severity; }
            set { severity = value; }
        }

        public string Selection
        {
            get { return selection; }
            set { selection = value; }
        } 
        #endregion
    }
    public sealed class TicketField
    {
        public TicketField(string name, string label, string type, int? order, string[] options = null)
        {
            Name = name;
            Label = string.IsNullOrWhiteSpace(label) ? name : label;
            Type = type;
            Order = order;
            Options = Array.AsReadOnly(options == null ? Array.Empty<string>() : (string[])options.Clone());
        }

        public string Name { get; }
        public string Label { get; }
        public string Type { get; }
        public int? Order { get; }
        public IReadOnlyList<string> Options { get; }

        internal bool IsChoice => Type == "select" || Type == "radio";

        internal Type ValueType => Type == "time" ? typeof(DateTime) :
            Type == "checkbox" ? typeof(bool) : typeof(string);

        internal object GetValue(Ticket ticket)
        {
            object value = ticket?.Attributes?[Name];
            if (value == null || value is string text && text.Length == 0) return null;
            if (Type == "checkbox")
            {
                if (value is bool flag) return flag;
                string raw = Convert.ToString(value, CultureInfo.InvariantCulture);
                if (raw == "0" || raw == "1") return raw == "1";
                return bool.TryParse(raw, out bool parsed) ? (object)parsed : null;
            }
            if (Type == "time")
            {
                if (value is DateTime date) return date;
                return DateTime.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture),
                    CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out date) ? (object)date : null;
            }
            return Convert.ToString(value, CultureInfo.CurrentCulture);
        }

        internal string DisplayValue(object value)
        {
            return Convert.ToString(value, CultureInfo.CurrentCulture);
        }
    }
}
