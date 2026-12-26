using MercProfileEditor.Models;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace MercProfileEditor
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<MercProfile> _profiles = new();
        private bool _isCapturingKey;
        private MercAssignmentOption? _capturedOption;
        private (byte OutputKey, byte Modifiers)? _pendingCustomCapture;

        public MainWindow()
        {
            InitializeComponent();

            MercKeyDefinitions.Validate();

            InitializeProfiles();

            ProfileList.ItemsSource = _profiles;
            ProfileList.SelectedIndex = 0;

            // Populate assignment categories.
            AssignmentCategoryCombo.ItemsSource =
                MercAssignmentCatalogue.Categories;

            UpdateMoveButtons();
        }

        private void InitializeProfiles()
        {
            _profiles.Add(new MercProfile
            {
                Name = "Default",
                IsDefault = true
            });

            _profiles.Add(new MercProfile
            {
                Name = "FPS Gaming"
            });

            _profiles.Add(new MercProfile
            {
                Name = "MMORPG"
            });

            _profiles.Add(new MercProfile
            {
                Name = "Strategy"
            });

            _profiles.Add(new MercProfile
            {
                Name = "Racing"
            });
        }
        private void AddProfile_Click(object sender, RoutedEventArgs e)
        {
            int profileNumber = 1;
            string profileName;

            // Find an unused profile name.
            do
            {
                profileName = $"New Profile {profileNumber}";
                profileNumber++;
            }
            while (_profiles.Any(p =>
                string.Equals(
                    p.Name,
                    profileName,
                    StringComparison.OrdinalIgnoreCase)));

            // Create a new custom profile.
            MercProfile newProfile = new()
            {
                Name = profileName,
                IsDefault = false
            };

            // Add the profile to the collection.
            _profiles.Add(newProfile);

            // Select the newly created profile.
            ProfileList.SelectedItem = newProfile;
        }
        private void RenameProfile_Click(object sender, RoutedEventArgs e)
        {
            // Check that a profile is selected.
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
            {
                MessageBox.Show(
                    "Please select a profile to rename.",
                    "Rename Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // The Default profile is protected.
            if (selectedProfile.IsDefault)
            {
                MessageBox.Show(
                    "The Default profile cannot be renamed.",
                    "Protected Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Open the rename dialog.
            RenameProfileWindow dialog = new(selectedProfile.Name)
            {
                Owner = this
            };

            if (dialog.ShowDialog() != true)
            {
                return;
            }

            string newName = dialog.ProfileName;

            // Prevent duplicate profile names.
            bool nameExists = _profiles.Any(p =>
                !ReferenceEquals(p, selectedProfile) &&
                string.Equals(
                    p.Name,
                    newName,
                    StringComparison.OrdinalIgnoreCase));

            if (nameExists)
            {
                MessageBox.Show(
                    "A profile with this name already exists.",
                    "Duplicate Profile Name",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Update the profile name.
            selectedProfile.Name = newName;

            // Refresh the displayed names.
            ProfileList.Items.Refresh();

            // Keep the renamed profile selected.
            ProfileList.SelectedItem = selectedProfile;
        }
        private void DeleteProfile_Click(object sender, RoutedEventArgs e)
        {
            // Check that a profile is selected.
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
            {
                MessageBox.Show(
                    "Please select a profile to delete.",
                    "Delete Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // Protect the Default profile.
            if (selectedProfile.IsDefault)
            {
                MessageBox.Show(
                    "The Default profile cannot be deleted.",
                    "Protected Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Request confirmation.
            MessageBoxResult result = MessageBox.Show(
                $"Are you sure you want to delete '{selectedProfile.Name}'?",
                "Confirm Profile Deletion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question,
                MessageBoxResult.No);

            if (result != MessageBoxResult.Yes)
            {
                return;
            }

            // Remember the current position.
            int selectedIndex = ProfileList.SelectedIndex;

            // Remove the profile.
            _profiles.Remove(selectedProfile);

            // Select the next available profile.
            int newIndex = Math.Min(selectedIndex, _profiles.Count - 1);

            ProfileList.SelectedIndex = newIndex;
        }
        private void DuplicateProfile_Click(object sender, RoutedEventArgs e)
        {
            // Check that a profile is selected.
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
            {
                MessageBox.Show(
                    "Please select a profile to duplicate.",
                    "Duplicate Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }

            // Default is protected.
            if (selectedProfile.IsDefault)
            {
                MessageBox.Show(
                    "The Default profile cannot be duplicated.",
                    "Protected Profile",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);

                return;
            }

            // Generate a unique name within the firmware's 14-character limit.
            int copyNumber = 1;
            string newName;

            do
            {
                string suffix = $" ({copyNumber})";

                int maxBaseLength = 14 - suffix.Length;

                string baseName = selectedProfile.Name;

                if (baseName.Length > maxBaseLength)
                {
                    baseName = baseName[..maxBaseLength];
                }

                newName = baseName + suffix;

                copyNumber++;
            }
            while (_profiles.Any(p =>
                string.Equals(
                    p.Name,
                    newName,
                    StringComparison.OrdinalIgnoreCase)));

            // Create a separate custom profile.
            MercProfile duplicatedProfile = new()
            {
                Name = newName,
                IsDefault = false
            };

            // Copy assignments independently from the original profile.
            foreach (var assignment in selectedProfile.KeyAssignments.Values)
            {
                duplicatedProfile.KeyAssignments[assignment.KeyId] =
                    new MercKeyAssignment
                    {
                        KeyId = assignment.KeyId,
                        OutputKey = assignment.OutputKey,
                        Modifiers = assignment.Modifiers
                    };
            }

            // Insert immediately after the original.
            int originalIndex = _profiles.IndexOf(selectedProfile);

            _profiles.Insert(originalIndex + 1, duplicatedProfile);

            // Select the duplicate.
            ProfileList.SelectedItem = duplicatedProfile;
        }

        private void SaveProfiles_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new SaveFileDialog
            {
                Title = "Save Merc Profiles",
                Filter = "Merc Profile Files (*.json)|*.json",
                DefaultExt = ".json",
                AddExtension = true,
                FileName = "MercProfiles.json"
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                // Create a separate serialisable file model.
                var file = new MercProfileFile
                {
                    FormatVersion = 1
                };

                // The Default profile is built into the application.
                // Only save custom profiles.
                foreach (MercProfile profile in _profiles)
                {
                    if (profile.IsDefault)
                        continue;

                    var savedProfile = new MercSavedProfile
                    {
                        Name = profile.Name
                    };

                    foreach (var assignment in profile.KeyAssignments)
                    {
                        savedProfile.KeyAssignments[assignment.Key] =
                            new MercSavedAssignment
                            {
                                OutputKey = assignment.Value.OutputKey,
                                Modifiers = assignment.Value.Modifiers
                            };
                    }

                    file.Profiles.Add(savedProfile);
                }

                var options = new JsonSerializerOptions
                {
                    WriteIndented = true,
                    PropertyNamingPolicy = JsonNamingPolicy.CamelCase
                };

                string json = JsonSerializer.Serialize(file, options);

                File.WriteAllText(dialog.FileName, json);

                MessageBox.Show(
                    "Profiles saved successfully.",
                    "Save Profiles",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Unable to save profiles:\n{ex.Message}",
                    "Save Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void LoadProfiles_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new OpenFileDialog
            {
                Title = "Load Merc Profiles",
                Filter = "Merc Profile Files (*.json)|*.json",
                DefaultExt = ".json",
                CheckFileExists = true
            };

            if (dialog.ShowDialog() != true)
                return;

            try
            {
                string json = File.ReadAllText(dialog.FileName);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                MercProfileFile? file =
                    JsonSerializer.Deserialize<MercProfileFile>(json, options);

                if (file == null)
                {
                    MessageBox.Show(
                        "The selected file does not contain valid profile data.",
                        "Load Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }

                if (file.FormatVersion != 1)
                {
                    MessageBox.Show(
                        $"Unsupported profile format version: {file.FormatVersion}",
                        "Load Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }

                MessageBox.Show(
                    $"Profile file read successfully.\n\n" +
                    $"Format version: {file.FormatVersion}\n" +
                    $"Custom profiles: {file.Profiles?.Count ?? 0}\n\n" +
                    "No profiles have been changed.",
                    "Load Profiles",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Unable to load profile file:\n{ex.Message}",
                    "Load Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void ProfileList_SelectionChanged(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            _pendingCustomCapture = null;
            _capturedOption = null;

            if (CaptureKeyButton != null)
            {
                CaptureKeyButton.Content = "Capture Key";
            }
            UpdateMoveButtons();
            UpdateAssignmentControls();
            UpdateCurrentAssignment();
            UpdateKeyboardColours();
            UpdateCatalogueSelection();

        }
        private void MoveUp_Click(object sender, RoutedEventArgs e)
        {
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
                return;

            // Default cannot be moved.
            if (selectedProfile.IsDefault)
                return;

            int currentIndex = _profiles.IndexOf(selectedProfile);

            // Index 0 is reserved for Default.
            if (currentIndex <= 1)
                return;

            _profiles.Move(currentIndex, currentIndex - 1);

            ProfileList.SelectedItem = selectedProfile;

            UpdateMoveButtons();
        }

        private void MoveDown_Click(object sender, RoutedEventArgs e)
        {
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
                return;

            // Default cannot be moved.
            if (selectedProfile.IsDefault)
                return;

            int currentIndex = _profiles.IndexOf(selectedProfile);

            // Cannot move beyond the last profile.
            if (currentIndex < 1 || currentIndex >= _profiles.Count - 1)
                return;

            _profiles.Move(currentIndex, currentIndex + 1);

            ProfileList.SelectedItem = selectedProfile;

            UpdateMoveButtons();
        }

        private void UpdateMoveButtons()
        {
            if (ProfileList.SelectedItem is not MercProfile selectedProfile)
            {
                MoveUpButton.IsEnabled = false;
                MoveDownButton.IsEnabled = false;
                return;
            }

            int currentIndex = _profiles.IndexOf(selectedProfile);

            MoveUpButton.IsEnabled =
                !selectedProfile.IsDefault && currentIndex > 1;

            MoveDownButton.IsEnabled =
                !selectedProfile.IsDefault &&
                currentIndex >= 1 &&
                currentIndex < _profiles.Count - 1;
        }
        private void MercKeyboard_KeySelected(
        object? sender,
        string keyId)
            {
                // Discard any unapplied capture when selecting another Merc key.
                _pendingCustomCapture = null;
                _capturedOption = null;

                if (_isCapturingKey)
                {
                    CancelKeyCapture();
                }
                else
                {
                    CaptureKeyButton.Content = "Capture Key";
                }
            MercKeyDefinition? definition =
                    MercKeyDefinitions.All.FirstOrDefault(k => k.Id == keyId);

                if (definition == null)
                {
                    SelectedKeyText.Text = keyId;
                    DefaultMappingText.Text = "Unknown key";
                    CurrentMappingText.Text = "Unknown key";
                    return;
                }

                SelectedKeyText.Text = definition.Label;

                string defaultMapping = GetDefaultMappingName(definition);

                DefaultMappingText.Text = defaultMapping;
                UpdateAssignmentControls();
                UpdateCurrentAssignment();
                UpdateCatalogueSelection();
        }
        private void AssignmentCategoryCombo_SelectionChanged(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // The event may fire while the window is initialising.
            if (CatalogueAssignmentCombo == null)
                return;

            CatalogueAssignmentCombo.ItemsSource = null;
            CatalogueAssignmentCombo.IsEnabled = false;

            if (AssignmentCategoryCombo.SelectedItem is not string category)
                return;

            // Populate assignments belonging to the selected category.
            CatalogueAssignmentCombo.ItemsSource =
                MercAssignmentCatalogue.GetByCategory(category);

            // Enable only when a custom profile and key are selected.
            bool canEdit =
                ProfileList.SelectedItem is MercProfile profile &&
                !profile.IsDefault &&
                !string.IsNullOrEmpty(MercKeyboard.SelectedKeyId);

            CatalogueAssignmentCombo.IsEnabled = canEdit;
        }

        private void UpdateAssignmentControls()
        {
            bool hasSelectedKey =
                !string.IsNullOrEmpty(MercKeyboard.SelectedKeyId);

            bool isCustomProfile =
                ProfileList.SelectedItem is MercProfile profile &&
                !profile.IsDefault;

            bool canEdit = hasSelectedKey && isCustomProfile;

            AssignmentCategoryCombo.IsEnabled = canEdit;
            CatalogueAssignmentCombo.IsEnabled =
                canEdit && AssignmentCategoryCombo.SelectedItem != null;
            ApplyAssignmentButton.IsEnabled = canEdit;
            CaptureKeyButton.IsEnabled = canEdit;
            RestoreDefaultButton.IsEnabled =
            canEdit &&
            ProfileList.SelectedItem is MercProfile selectedProfile &&
            selectedProfile.KeyAssignments.ContainsKey(
                MercKeyboard.SelectedKeyId!);
        }

        private void UpdateCurrentAssignment()
        {
            string? keyId = MercKeyboard.SelectedKeyId;

            if (string.IsNullOrEmpty(keyId))
            {
                CurrentMappingText.Text = "Select a key";
                return;
            }

            MercKeyDefinition? definition =
                MercKeyDefinitions.All.FirstOrDefault(k => k.Id == keyId);

            if (definition == null)
            {
                CurrentMappingText.Text = "Unknown key";
                return;
            }

            // Start with the original mapping.
            string mapping = GetDefaultMappingName(definition);

            // Check whether the selected profile overrides this key.
            if (ProfileList.SelectedItem is MercProfile profile &&
                !profile.IsDefault &&
                profile.KeyAssignments.TryGetValue(keyId, out var assignment))
            {
                // Find a friendly name in the assignment catalogue.
                MercAssignmentOption? option =
                    MercAssignmentCatalogue.Find(
                        assignment.OutputKey,
                        assignment.Modifiers);

                if (option != null)
                {
                    mapping = option.Name;
                }
                else
                {
                    // Format custom key and modifier combinations.
                    mapping = FormatCustomAssignment(
                        assignment.OutputKey,
                        assignment.Modifiers);
                }
            }

            CurrentMappingText.Text = mapping;
        }

        private void UpdateCatalogueSelection()
        {
            if (MercKeyboard == null ||
                AssignmentCategoryCombo == null ||
                CatalogueAssignmentCombo == null)
            {
                return;
            }
            // Clear the previous selection.
            AssignmentCategoryCombo.SelectedItem = null;
            CatalogueAssignmentCombo.SelectedItem = null;

            string? keyId = MercKeyboard.SelectedKeyId;

            if (string.IsNullOrEmpty(keyId))
                return;

            MercKeyDefinition? definition =
                MercKeyDefinitions.All.FirstOrDefault(k => k.Id == keyId);

            if (definition == null)
                return;

            // Start with the physical key's default assignment.
            byte outputKey = definition.DefaultOutputKey;
            byte modifiers = definition.DefaultModifiers;

            // Use the selected profile's override where applicable.
            if (ProfileList.SelectedItem is MercProfile profile &&
                !profile.IsDefault &&
                profile.KeyAssignments.TryGetValue(keyId, out var assignment))
            {
                outputKey = assignment.OutputKey;
                modifiers = assignment.Modifiers;
            }

            // Find the first matching catalogue entry.
            MercAssignmentOption? option =
                MercAssignmentCatalogue.Find(outputKey, modifiers);

            if (option == null)
                return;

            // Selecting the category populates the assignment dropdown.
            AssignmentCategoryCombo.SelectedItem = option.Category;

            // Select the matching assignment within that category.
            CatalogueAssignmentCombo.SelectedItem =
                CatalogueAssignmentCombo.Items
                    .OfType<MercAssignmentOption>()
                    .FirstOrDefault(o =>
                        o.OutputKey == outputKey &&
                        o.Modifiers == modifiers);
        }

        private void CatalogueAssignmentCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
            {
                if (_isCapturingKey)
                    return;

                if (CatalogueAssignmentCombo.SelectedItem == null)
                    return;

                _pendingCustomCapture = null;
                _capturedOption = null;

                CaptureKeyButton.Content = "Capture Key";
            }

        private void UpdateKeyboardColours()
        {
            if (MercKeyboard == null)
                return;
            if (ProfileList.SelectedItem is MercProfile profile &&
                !profile.IsDefault)
            {
                MercKeyboard.SetCustomisedKeys(
                    profile.KeyAssignments.Keys);
            }
            else
            {
                // Default profile has no custom overrides.
                MercKeyboard.SetCustomisedKeys(Array.Empty<string>());
            }
        }

        private void CaptureKey_Click(object sender, RoutedEventArgs e)
        {
            if (ProfileList.SelectedItem is not MercProfile profile ||
                profile.IsDefault ||
                string.IsNullOrEmpty(MercKeyboard.SelectedKeyId))
                return;

            _isCapturingKey = true;
            _capturedOption = null;
            _pendingCustomCapture = null;

            CaptureKeyButton.Content = "Press a key...";
            CaptureKeyButton.IsEnabled = false;

            // Give the main window keyboard focus.
            Focus();
            Keyboard.Focus(this);
        }

        private void MainWindow_PreviewKeyDown(
            object sender,
            System.Windows.Input.KeyEventArgs e)
        {
            if (!_isCapturingKey)
                return;

            e.Handled = true;
            // Resolve keys reported through WPF's system key handling.
            Key actualKey = e.Key == Key.System
                ? e.SystemKey
                : e.Key;

            // Escape cancels capture.
            if (e.Key == System.Windows.Input.Key.Escape)
            {
                CancelKeyCapture();
                return;
            }

            // Wait for a non-modifier key before completing capture.
            if (actualKey == Key.LeftCtrl ||
                actualKey == Key.RightCtrl ||
                actualKey == Key.LeftShift ||
                actualKey == Key.RightShift ||
                actualKey == Key.LeftAlt ||
                actualKey == Key.RightAlt ||
                actualKey == Key.LWin ||
                actualKey == Key.RWin)
            {
                return;
            }

            byte? hidKey = ConvertWpfKeyToHid(actualKey);

            if (hidKey == null)
            {
                _isCapturingKey = false;
                _capturedOption = null;

                CaptureKeyButton.Content = "Unsupported key";
                CaptureKeyButton.IsEnabled = true;

                return;
            }

            // Capture the currently held modifiers.
            byte modifiers = GetCapturedModifiers();

            // Find the matching key and modifier combination.
            _capturedOption =
                MercAssignmentCatalogue.Find(hidKey.Value, modifiers);

            if (_capturedOption == null)
            {
                // Keep the captured HID values as a pending custom assignment.
                _pendingCustomCapture = (hidKey.Value, modifiers);

                // No catalogue preset represents this combination.
                AssignmentCategoryCombo.SelectedItem = null;
                CatalogueAssignmentCombo.SelectedItem = null;

                CaptureKeyButton.Content =
                    $"Custom: HID 0x{hidKey.Value:X2}, Mod 0x{modifiers:X2}";

                _isCapturingKey = false;
                CaptureKeyButton.IsEnabled = true;

                return;
            }

            // Update the catalogue dropdowns.
            AssignmentCategoryCombo.SelectedItem = _capturedOption.Category;
            CatalogueAssignmentCombo.SelectedItem = _capturedOption;

            CaptureKeyButton.Content = $"Captured: {_capturedOption.Name}";

            _isCapturingKey = false;
            CaptureKeyButton.IsEnabled = true;
        }

        private void CancelKeyCapture()
        {
            _isCapturingKey = false;
            _capturedOption = null;
            _pendingCustomCapture = null;

            CaptureKeyButton.Content = "Capture Key";
            UpdateAssignmentControls();
        }

        private static byte? ConvertWpfKeyToHid(System.Windows.Input.Key key)
        {
            // Letters A-Z
            if (key >= System.Windows.Input.Key.A &&
                key <= System.Windows.Input.Key.Z)
            {
                return (byte)(0x04 + key - System.Windows.Input.Key.A);
            }

            // Number row 0-9
            if (key >= System.Windows.Input.Key.D1 &&
                key <= System.Windows.Input.Key.D9)
            {
                return (byte)(0x1E + key - System.Windows.Input.Key.D1);
            }

            if (key == System.Windows.Input.Key.D0)
                return 0x27;

            // Function keys F1-F12
            if (key >= System.Windows.Input.Key.F1 &&
                key <= System.Windows.Input.Key.F12)
            {
                return (byte)(0x3A + key - System.Windows.Input.Key.F1);
            }

            // Function keys F13-F24
            if (key >= System.Windows.Input.Key.F13 &&
                key <= System.Windows.Input.Key.F24)
            {
                return (byte)(0x68 + key - System.Windows.Input.Key.F13);
            }

            return key switch
            {
                System.Windows.Input.Key.Right => 0x4F,
                System.Windows.Input.Key.Left => 0x50,
                System.Windows.Input.Key.Down => 0x51,
                System.Windows.Input.Key.Up => 0x52,
                System.Windows.Input.Key.Enter => 0x28,
                System.Windows.Input.Key.Tab => 0x2B,
                System.Windows.Input.Key.Space => 0x2C,
                System.Windows.Input.Key.Back => 0x2A,
                System.Windows.Input.Key.Delete => 0x4C,
                // Standard punctuation keys
                System.Windows.Input.Key.OemMinus => 0x2D,
                System.Windows.Input.Key.OemPlus => 0x2E,
                System.Windows.Input.Key.OemOpenBrackets => 0x2F,
                System.Windows.Input.Key.OemCloseBrackets => 0x30,
                System.Windows.Input.Key.Oem5 => 0x31,
                System.Windows.Input.Key.Oem1 => 0x33,
                System.Windows.Input.Key.Oem7 => 0x34,
                System.Windows.Input.Key.Oem3 => 0x35,
                System.Windows.Input.Key.OemComma => 0x36,
                System.Windows.Input.Key.OemPeriod => 0x37,
                System.Windows.Input.Key.OemQuestion => 0x38,

                // Numeric keypad operators
                System.Windows.Input.Key.Divide => 0x54,
                System.Windows.Input.Key.Multiply => 0x55,
                System.Windows.Input.Key.Subtract => 0x56,
                System.Windows.Input.Key.Add => 0x57,
                System.Windows.Input.Key.Decimal => 0x63,
                _ => null
            };
        }

        private static byte GetCapturedModifiers()
        {
            byte modifiers = 0;

            if (Keyboard.IsKeyDown(Key.LeftCtrl))
                modifiers |= 0x01;

            if (Keyboard.IsKeyDown(Key.LeftShift))
                modifiers |= 0x02;

            if (Keyboard.IsKeyDown(Key.LeftAlt))
                modifiers |= 0x04;

            if (Keyboard.IsKeyDown(Key.LWin))
                modifiers |= 0x08;

            if (Keyboard.IsKeyDown(Key.RightCtrl))
                modifiers |= 0x10;

            if (Keyboard.IsKeyDown(Key.RightShift))
                modifiers |= 0x20;

            if (Keyboard.IsKeyDown(Key.RightAlt))
                modifiers |= 0x40;

            if (Keyboard.IsKeyDown(Key.RWin))
                modifiers |= 0x80;

            return modifiers;
        }

        private void ApplyAssignment_Click(object sender, RoutedEventArgs e)
        {
            // Only custom profiles can be modified.
            if (ProfileList.SelectedItem is not MercProfile profile ||
                profile.IsDefault)
                return;

            // A physical gaming key must be selected.
            string? keyId = MercKeyboard.SelectedKeyId;

            if (string.IsNullOrEmpty(keyId))
                return;

            // Validate the physical key identifier.
            MercKeyDefinition? definition =
                MercKeyDefinitions.All.FirstOrDefault(k => k.Id == keyId);

            if (definition == null)
                return;

            byte outputKey;
            byte modifiers;

            if (_pendingCustomCapture is { } customCapture)
            {
                // Use the captured combination when no catalogue preset exists.
                outputKey = customCapture.OutputKey;
                modifiers = customCapture.Modifiers;
            }
            else if (CatalogueAssignmentCombo.SelectedItem is
                     MercAssignmentOption selectedOption)
            {
                // Otherwise use the selected catalogue assignment.
                outputKey = selectedOption.OutputKey;
                modifiers = selectedOption.Modifiers;
            }
            else
            {
                // Nothing valid has been selected.
                return;
            }

            // If the assignment matches the default, remove any override.
            if (outputKey == definition.DefaultOutputKey &&
                modifiers == definition.DefaultModifiers)
            {
                profile.KeyAssignments.Remove(keyId);
            }
            else
            {
                // Store the custom assignment.
                profile.KeyAssignments[keyId] = new MercKeyAssignment
                {
                    KeyId = keyId,
                    OutputKey = outputKey,
                    Modifiers = modifiers
                };
            }

            // Update the displayed current assignment.
            UpdateCurrentAssignment();
            UpdateKeyboardColours();
            UpdateAssignmentControls();
            UpdateCatalogueSelection();
            _pendingCustomCapture = null;
            _capturedOption = null;
            CaptureKeyButton.Content = "Capture Key";
        }

        private void RestoreDefault_Click(object sender, RoutedEventArgs e)
        {
            // Never modify the protected Default profile.
            if (ProfileList.SelectedItem is not MercProfile profile ||
                profile.IsDefault)
                return;

            // A physical gaming key must be selected.
            string? keyId = MercKeyboard.SelectedKeyId;

            if (string.IsNullOrEmpty(keyId))
                return;

            // Confirm this is a recognised gaming key.
            if (!MercKeyDefinitions.All.Any(k => k.Id == keyId))
                return;

            // Remove the custom override.
            // The key will inherit its original mapping.
            profile.KeyAssignments.Remove(keyId);

            // Refresh the assignment display.
            UpdateCurrentAssignment();

            // Reset the assignment dropdown.
            UpdateKeyboardColours();
            UpdateAssignmentControls();
            UpdateCatalogueSelection();

        }

        private static string GetDefaultMappingName(
        MercKeyDefinition definition)
            {
                // Modifier-only keys.
                if (definition.DefaultOutputKey == 0)
                {
                    return definition.DefaultModifiers switch
                    {
                        0x01 => "Left Ctrl",
                        0x02 => "Left Shift",
                        0x04 => "Left Alt",
                        _ => "Unknown Modifier"
                    };
                }

                // Standard letters.
                if (definition.DefaultOutputKey >= 0x04 &&
                    definition.DefaultOutputKey <= 0x1D)
                {
                    char letter =
                        (char)('A' + definition.DefaultOutputKey - 0x04);

                    return letter.ToString();
                }

                // Number row 1-9.
                if (definition.DefaultOutputKey >= 0x1E &&
                    definition.DefaultOutputKey <= 0x26)
                {
                    int number = definition.DefaultOutputKey - 0x1E + 1;
                    return number.ToString();
                }

                return definition.DefaultOutputKey switch
                {
                    0x27 => "0",
                    0x2D => "-",
                    0x2B => "Tab",
                    0x2C => "Space",
                    0x39 => "Caps Lock",
                    0x46 => "Print Screen",
                    0x76 => "F23",
                    0x79 => "F24",
                    _ => $"HID 0x{definition.DefaultOutputKey:X2}"
                };
            }
        private static string FormatCustomAssignment(
        byte outputKey,
        byte modifiers)
            {
                List<string> parts = new();

                if ((modifiers & 0x01) != 0) parts.Add("Ctrl");
                if ((modifiers & 0x02) != 0) parts.Add("Shift");
                if ((modifiers & 0x04) != 0) parts.Add("Alt");
                if ((modifiers & 0x08) != 0) parts.Add("Win");

                if ((modifiers & 0x10) != 0) parts.Add("Right Ctrl");
                if ((modifiers & 0x20) != 0) parts.Add("Right Shift");
                if ((modifiers & 0x40) != 0) parts.Add("Right Alt");
                if ((modifiers & 0x80) != 0) parts.Add("Right Win");

                // Find the ordinary key name using the catalogue.
                MercAssignmentOption? keyOption =
                    MercAssignmentCatalogue.Find(outputKey, 0);

                if (keyOption != null)
                {
                    parts.Add(keyOption.Name);
                }
                else
                {
                    parts.Add($"HID 0x{outputKey:X2}");
                }

                return string.Join("+", parts);
            }
    }
}