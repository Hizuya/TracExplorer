using System.Windows.Forms;

namespace TracExplorer.Common
{
    public static class FieldValidation
    {
        public static void SetError(ErrorProvider errors, Control field, Label label, string message, string caption = "")
        {
            errors.SetError(field, message);
            field.AccessibleDescription = message;
            label.Text = message.Length == 0 || caption.Length == 0
                ? caption + message
                : caption + "  " + message;
        }
    }
}
