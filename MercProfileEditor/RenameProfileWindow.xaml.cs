using System.Windows;
using System.Linq;

namespace MercProfileEditor
{
    public partial class RenameProfileWindow : Window
    {
        public string ProfileName { get; private set; }

        public RenameProfileWindow(string currentName)
        {
            InitializeComponent();

            ProfileName = currentName;
            ProfileNameTextBox.Text = currentName;

            ProfileNameTextBox.Focus();
            ProfileNameTextBox.SelectAll();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            string newName = ProfileNameTextBox.Text.Trim();

            if (string.IsNullOrWhiteSpace(newName))
            {
                MessageBox.Show(
                    "Profile name cannot be empty.",
                    "Invalid Profile Name",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }
            // Reject control characters in profile names.
            if (newName.Any(char.IsControl))
            {
                MessageBox.Show(
                    "Profile names cannot contain control characters.",
                    "Invalid Profile Name",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            ProfileName = newName;
            DialogResult = true;
        }
    }
}