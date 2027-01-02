using MercProfileEditor.Models;
using MercProfileEditor.Services;
using Microsoft.Win32;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;

namespace MercProfileEditor
{
    public partial class MainWindow : Window
    {
        private readonly ObservableCollection<MercProfile> _profiles = new();
        private readonly MercSerialService _serialService = new();
        private bool _autoConnectEnabled = true;
        private bool _waitingForReconnect = false;
        private bool _isDetectingAdapter;
        private int _connectionStateVersion;
        private readonly DispatcherTimer _connectionMonitor = new()
        {
            Interval = TimeSpan.FromSeconds(2)
        };
        private bool _isCapturingKey;
        private (byte OutputKey, byte Modifiers)? _pendingCustomCapture;
        private bool _preserveFailedSession;
        private bool _updatingCatalogueSelection;


        public MainWindow()
        {
            InitializeComponent();
            _connectionMonitor.Tick += ConnectionMonitor_Tick;
            _connectionMonitor.Start();
            Loaded += MainWindow_Loaded;

            WindowStartupLocation = WindowStartupLocation.Manual;

            Left = SystemParameters.WorkArea.Left +
                   (SystemParameters.WorkArea.Width - Width) / 2;

            Top = SystemParameters.WorkArea.Top +
                  (SystemParameters.WorkArea.Height - Height) / 2;

            LoadWindowSettings();

            MercKeyDefinitions.Validate();

            InitializeProfiles();

            ProfileList.ItemsSource = _profiles;
            ProfileList.SelectedIndex = 0;

            // Populate assignment categories.
            AssignmentCategoryCombo.ItemsSource =
                MercAssignmentCatalogue.Categories;
            LoadSession();
            UpdateMoveButtons();
        }
        private async void ValidateProfilesButton_Click(
    object sender,
    RoutedEventArgs e)
        {
            if (!_serialService.IsConnected || _isDetectingAdapter)
                return;

            byte[] payload;

            try
            {
                // Validate the current profiles before encoding.
                MercProfileFile validationFile = CreateProfileFile();

                string? validationError =
                    ValidateProfileFile(validationFile);

                if (validationError != null)
                {
                    MessageBox.Show(
                        validationError,
                        "Profile Validation Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                payload = MercMprfEncoder.Encode(_profiles);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "MPRF Encoding Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                return;
            }

            MessageBoxResult confirmation = MessageBox.Show(
                $"Transfer {payload.Length} bytes to the Merc USB Adapter?\n\n" +
                "Do not type or use the Merc keyboard during transfer.\n\n" +
                "The firmware will validate the profiles but will NOT " +
                "activate or permanently save them.",
                "Confirm Profile Validation",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning,
                MessageBoxResult.No);

            if (confirmation != MessageBoxResult.Yes)
                return;

            // Prevent competing serial operations.
            _connectionMonitor.Stop();

            ValidateProfilesButton.IsEnabled = false;
            PingButton.IsEnabled = false;
            CapsButton.IsEnabled = false;
            ConnectButton.IsEnabled = false;
            RefreshPortsButton.IsEnabled = false;

            ConnectionStatusText.Text = "Validating profiles...";

            try
            {
                // Execute serial transfer without blocking WPF.
                var progress = new Progress<string>(status =>
                {
                    ConnectionStatusText.Text = status;
                });

                string response = await Task.Run(() =>
                    _serialService.ValidateProfiles(payload, progress));

                bool success = response.StartsWith(
                    "MERC:OK:PROFILES_VALIDATED:",
                    StringComparison.Ordinal);

                ConnectionStatusText.Text = success
                    ? "Profiles validated"
                    : "Profile validation rejected";

                MessageBox.Show(
                    response,
                    "Merc Profile Validation Result",
                    MessageBoxButton.OK,
                    success
                        ? MessageBoxImage.Information
                        : MessageBoxImage.Warning);
            }
            catch (Exception ex)
            {
                ConnectionStatusText.Text = "Validation transfer failed";

                MessageBox.Show(
                    ex.Message,
                    "Profile Transfer Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                // Restore connection controls.
                bool connected = _serialService.IsConnected;

                ConnectButton.IsEnabled = true;
                PingButton.IsEnabled = connected;
                CapsButton.IsEnabled = connected;
                ValidateProfilesButton.IsEnabled = connected;

                ComPortCombo.IsEnabled = !connected;
                RefreshPortsButton.IsEnabled = !connected;

                _connectionMonitor.Start();
            }
        }
        private void RefreshComPorts()
        {
            string? previousSelection = ComPortCombo.SelectedItem as string;

            string[] ports = MercSerialService.GetAvailablePorts();

            ComPortCombo.ItemsSource = ports;

            if (previousSelection != null &&
                ports.Contains(previousSelection))
            {
                ComPortCombo.SelectedItem = previousSelection;
            }
            else if (ports.Length > 0)
            {
                ComPortCombo.SelectedIndex = 0;
            }
        }

        private async void RefreshPorts_Click(object sender, RoutedEventArgs e)
        {
            // Prevent overlapping detection attempts.
            if (_isDetectingAdapter || _serialService.IsConnected)
                return;

            _isDetectingAdapter = true;
            RefreshPortsButton.IsEnabled = false;
            int detectionVersion = _connectionStateVersion;

            try
            {
                RefreshComPorts();

                ConnectionStatusText.Text = "Searching for Merc USB Adapter...";

                // Perform WMI enumeration and serial probing
                // without blocking the WPF interface.
                string[] verifiedPorts = await Task.Run(() =>
                {
                    string[] candidates =
                        MercSerialService.GetCandidateMercPorts();

                    return candidates
                        .Where(MercSerialService.VerifyMercAdapter)
                        .ToArray();
                });
                if (detectionVersion != _connectionStateVersion ||
                    _serialService.IsConnected)
                {
                    return;
                }
                if (verifiedPorts.Length == 1)
                {
                    ComPortCombo.SelectedItem = verifiedPorts[0];

                    if (_autoConnectEnabled)
                    {
                        ConnectionStatusText.Text =
                            $"Merc USB Adapter found ({verifiedPorts[0]})";

                        ConnectButton_Click(
                            ConnectButton,
                            new RoutedEventArgs());
                    }
                    else
                    {
                        ConnectionStatusText.Text = "Disconnected manually";
                    }
                }
                else if (verifiedPorts.Length > 1)
                {
                    ConnectionStatusText.Text =
                        "Multiple Merc adapters found. Select a COM port.";
                }
                else
                {
                    ConnectionStatusText.Text = _autoConnectEnabled
                        ? "No Merc USB Adapter detected"
                        : "Disconnected manually";
                }
            }
            catch (Exception ex)
            {
                ConnectionStatusText.Text = "Detection failed";

                MessageBox.Show(
                    ex.Message,
                    "Adapter Detection Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
            finally
            {
                _isDetectingAdapter = false;

                if (!_serialService.IsConnected)
                    RefreshPortsButton.IsEnabled = true;
            }
        }

        private void MainWindow_Loaded(object sender, RoutedEventArgs e)
        {
            Loaded -= MainWindow_Loaded;

            RefreshPorts_Click(
                RefreshPortsButton,
                new RoutedEventArgs());
        }

        private async void ConnectionMonitor_Tick(object? sender, EventArgs e)
        {
            // Handle an unexpected USB disconnection.
            if (ConnectButton.Content?.ToString() == "Disconnect")
            {
                if (_serialService.IsConnected)
                    return;

                try
                {
                    _serialService.Disconnect();
                }
                catch
                {
                    // The device may already be disconnected.
                }

                ConnectButton.Content = "Connect";
                ConnectionStatusText.Text = "Adapter disconnected";

                PingButton.IsEnabled = false;
                CapsButton.IsEnabled = false;
                ValidateProfilesButton.IsEnabled = false;

                ComPortCombo.IsEnabled = true;
                RefreshPortsButton.IsEnabled = true;

                _waitingForReconnect = _autoConnectEnabled;
                return;
            }

            // Respect manual disconnection and prevent overlapping scans.
            if (!_autoConnectEnabled ||
                !_waitingForReconnect ||
                _isDetectingAdapter)
            {
                return;
            }

            _isDetectingAdapter = true;
            int detectionVersion = _connectionStateVersion;

            try
            {
                // Run USB enumeration and serial verification
                // without blocking the WPF interface.
                string[] verifiedPorts = await Task.Run(() =>
                {
                    string[] candidates =
                        MercSerialService.GetCandidateMercPorts();

                    return candidates
                        .Where(MercSerialService.VerifyMercAdapter)
                        .ToArray();
                });

                // Connection state may have changed while scanning.
                if (detectionVersion != _connectionStateVersion ||
                    !_autoConnectEnabled ||
                    !_waitingForReconnect ||
                    _serialService.IsConnected ||
                    ConnectButton.Content?.ToString() != "Connect")

                {
                    return;
                }

                // Never automatically choose between multiple adapters.
                if (verifiedPorts.Length != 1)
                    return;

                RefreshComPorts();
                ComPortCombo.SelectedItem = verifiedPorts[0];

                ConnectButton_Click(
                    ConnectButton,
                    new RoutedEventArgs());

                if (_serialService.IsConnected)
                {
                    _waitingForReconnect = false;

                    ConnectionStatusText.Text =
                        $"Reconnected to {verifiedPorts[0]}";
                }
            }
            catch
            {
                // Keep waiting and retry on a later timer tick.
            }
            finally
            {
                _isDetectingAdapter = false;
            }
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

        private void ConnectButton_Click(object sender, RoutedEventArgs e)
        {
            _connectionStateVersion++;
            if (_serialService.IsConnected)
            {
                _autoConnectEnabled = false;
                try
                {
                    _serialService.Disconnect();

                    ConnectButton.Content = "Connect";
                    ConnectionStatusText.Text = "Disconnected";
                    PingButton.IsEnabled = false;
                    CapsButton.IsEnabled = false;
                    ValidateProfilesButton.IsEnabled = false;
                    ComPortCombo.IsEnabled = true;
                    RefreshPortsButton.IsEnabled = true;
                }
                catch (Exception ex)
                {
                    ConnectionStatusText.Text = "Disconnect error";
                    MessageBox.Show(
                        ex.Message,
                        "Serial Connection Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                }

                return;
            }

            if (ComPortCombo.SelectedItem is not string portName)
            {
                MessageBox.Show(
                    "Please select a COM port.",
                    "Adapter Connection",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
                return;
            }

            try
            {
                _serialService.Connect(portName);
                _autoConnectEnabled = true;
                ConnectButton.Content = "Disconnect";
                ConnectionStatusText.Text = $"Connected to {portName}";
                PingButton.IsEnabled = true;
                CapsButton.IsEnabled = true;
                ValidateProfilesButton.IsEnabled = true;
                ComPortCombo.IsEnabled = false;
                RefreshPortsButton.IsEnabled = false;
            }
            catch (Exception ex)
            {
                ConnectionStatusText.Text = "Connection failed";

                MessageBox.Show(
                    ex.Message,
                    "Serial Connection Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        private void PingButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string response = _serialService.Ping();

                ConnectionStatusText.Text = "Adapter responding";

                MessageBox.Show(
                    response,
                    "Merc Adapter PING",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                ConnectionStatusText.Text = "PING failed";

                MessageBox.Show(
                    ex.Message,
                    "Merc Adapter PING Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void CapsButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                string response = _serialService.GetCapabilities();

                MessageBox.Show(
                    response,
                    "Merc Adapter Capabilities",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "Capabilities Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private static readonly string SessionDirectory =
            Path.Combine(
                Environment.GetFolderPath(
                    Environment.SpecialFolder.LocalApplicationData),
                "MercProfileEditor");

        private static readonly string SessionFilePath =
            Path.Combine(
                SessionDirectory,
                "session.json");

        private static readonly string WindowSettingsFilePath =
            Path.Combine(
                SessionDirectory,
                "window.json");

        private void LoadWindowSettings()
        {
            if (!File.Exists(WindowSettingsFilePath))
                return;

            try
            {
                string json = File.ReadAllText(WindowSettingsFilePath);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                MercWindowSettings? settings =
                    JsonSerializer.Deserialize<MercWindowSettings>(json, options);

                if (settings == null)
                    return;

                // Reject invalid dimensions.
                if (!double.IsFinite(settings.Left) ||
                    !double.IsFinite(settings.Top) ||
                    !double.IsFinite(settings.Width) ||
                    !double.IsFinite(settings.Height) ||
                    settings.Width < MinWidth ||
                    settings.Height < MinHeight)
                {
                    return;
                }

                Rect savedBounds = new Rect(
                    settings.Left,
                    settings.Top,
                    settings.Width,
                    settings.Height);

                // Check whether the saved position is still visible.
                // Check whether the saved window intersects a connected monitor.
                bool isVisible = System.Windows.Forms.Screen.AllScreens.Any(screen =>
                {
                    var bounds = screen.WorkingArea;

                    Rect monitorBounds = new Rect(
                        bounds.Left,
                        bounds.Top,
                        bounds.Width,
                        bounds.Height);

                    return savedBounds.IntersectsWith(monitorBounds);
                });

                if (!isVisible)
                    return;

                // Restore the saved window position and dimensions.
                WindowStartupLocation = WindowStartupLocation.Manual;

                Left = settings.Left;
                Top = settings.Top;
                Width = settings.Width;
                Height = settings.Height;

                if (settings.IsMaximized)
                {
                    // Maximise only after the window has been displayed
                    // at its restored position.
                    Dispatcher.BeginInvoke(
                        new Action(() =>
                        {
                            WindowState = WindowState.Maximized;
                        }),
                        System.Windows.Threading.DispatcherPriority.Loaded);
                }
            }
            catch
            {
                // Invalid settings: retain primary-monitor startup position.
            }
        }
        private void LoadSession()
        {
            if (!File.Exists(SessionFilePath))
                return;

            try
            {
                string json = File.ReadAllText(SessionFilePath);

                var options = new JsonSerializerOptions
                {
                    PropertyNameCaseInsensitive = true
                };

                MercProfileFile? file =
                    JsonSerializer.Deserialize<MercProfileFile>(json, options);

                if (file == null)
                    throw new InvalidDataException("Session file is empty.");

                string? validationError = ValidateProfileFile(file);

                if (validationError != null)
                    throw new InvalidDataException(validationError);

                // Prepare profiles before modifying the live collection.
                List<MercProfile> importedProfiles =
                    CreateProfilesFromFile(file);

                // Restore the previous custom profiles.
                ReplaceCustomProfiles(importedProfiles);
            }
            catch (Exception ex)
            {
                string recoveryMessage = "";

                try
                {
                    // Preserve the invalid session before a new one is saved.
                    if (File.Exists(SessionFilePath))
                    {
                        string timestamp =
                            DateTime.Now.ToString("yyyyMMdd_HHmmss");

                        string invalidPath = Path.Combine(
                            SessionDirectory,
                            $"session_{timestamp}.invalid.json");

                        File.Move(SessionFilePath, invalidPath);

                        recoveryMessage =
                            $"\n\nThe invalid session was preserved as:\n" +
                            Path.GetFileName(invalidPath);
                    }
                }
                catch (Exception backupEx)
                {
                    // Do not overwrite the original session on application exit.
                    _preserveFailedSession = true;

                    recoveryMessage =
                        $"\n\nUnable to preserve the invalid session:\n" +
                        backupEx.Message +
                        "\n\nAutomatic session saving has been disabled " +
                        "for this application session.";
                }

                MessageBox.Show(
                    $"Unable to restore the previous session:\n{ex.Message}" +
                    recoveryMessage +
                    "\n\nThe built-in profiles will be used instead.",
                    "Session Restore Warning",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void SaveSession()
        {
            // Build the session data without modifying live profiles.
            MercProfileFile file = CreateProfileFile();

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            string json = JsonSerializer.Serialize(file, options);

            // Ensure the per-user application directory exists.
            Directory.CreateDirectory(SessionDirectory);

            // Write the new session to a temporary file first.
            string temporaryPath = SessionFilePath + ".tmp";

            File.WriteAllText(temporaryPath, json);

            try
            {
                if (File.Exists(SessionFilePath))
                {
                    // Atomically replace the existing session file.
                    File.Replace(
                        temporaryPath,
                        SessionFilePath,
                        null);
                }
                else
                {
                    // First run: no previous session exists.
                    File.Move(
                        temporaryPath,
                        SessionFilePath);
                }
            }
            finally
            {
                // Remove any leftover temporary file.
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }

        private void MainWindow_Closing(
            object? sender,
            System.ComponentModel.CancelEventArgs e)
        {
            _connectionMonitor.Stop();
            _serialService.Dispose();
            // Save profiles unless a failed recovery must be preserved.
            if (!_preserveFailedSession)
            {
                try
                {
                    SaveSession();
                }
                catch (Exception ex)
                {
                    MessageBox.Show(
                        $"Unable to save the current session:\n{ex.Message}",
                        "Session Save Error",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);
                }
            }

            // Window settings must save independently of profile data.
            try
            {
                SaveWindowSettings();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Unable to save window settings:\n{ex.Message}",
                    "Window Settings Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }

        private void SaveWindowSettings()
        {
            // RestoreBounds contains the normal window dimensions,
            // even when the window is currently maximised.
            Rect bounds = RestoreBounds;

            var settings = new MercWindowSettings
            {
                Left = bounds.Left,
                Top = bounds.Top,
                Width = bounds.Width,
                Height = bounds.Height,
                IsMaximized = WindowState == WindowState.Maximized
            };

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                PropertyNamingPolicy = JsonNamingPolicy.CamelCase
            };

            string json = JsonSerializer.Serialize(settings, options);

            Directory.CreateDirectory(SessionDirectory);

            // Write to a temporary file before replacing the existing file.
            string temporaryPath = WindowSettingsFilePath + ".tmp";

            File.WriteAllText(temporaryPath, json);

            try
            {
                if (File.Exists(WindowSettingsFilePath))
                {
                    File.Replace(
                        temporaryPath,
                        WindowSettingsFilePath,
                        null);
                }
                else
                {
                    File.Move(
                        temporaryPath,
                        WindowSettingsFilePath);
                }
            }
            finally
            {
                if (File.Exists(temporaryPath))
                    File.Delete(temporaryPath);
            }
        }

        private void AddProfile_Click(object sender, RoutedEventArgs e)
        {
            if (_profiles.Count(p => !p.IsDefault) >= 8)
            {
                MessageBox.Show(
                    "The Merc USB Adapter supports a maximum of 8 custom profiles.\n\n" +
                    "Delete an existing custom profile before adding another.",
                    "Profile Limit Reached",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }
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
            if (_profiles.Count(p => !p.IsDefault) >= 8)
            {
                MessageBox.Show(
                    "The Merc USB Adapter supports a maximum of 8 custom profiles.\n\n" +
                    "Delete an existing custom profile before duplicating another.",
                    "Profile Limit Reached",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);

                return;
            }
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

        private MercProfileFile CreateProfileFile()
        {
            var file = new MercProfileFile
            {
                FormatVersion = 1,
                Profiles = new()
            };

            foreach (MercProfile profile in _profiles)
            {
                if (profile.IsDefault)
                    continue;

                var savedProfile = new MercSavedProfile
                {
                    Name = profile.Name,
                    KeyAssignments = new()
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

            return file;
        }

        private static List<MercProfile> CreateProfilesFromFile(
            MercProfileFile file)
        {
            var importedProfiles = new List<MercProfile>();

            foreach (MercSavedProfile savedProfile in file.Profiles)
            {
                var profile = new MercProfile
                {
                    Name = savedProfile.Name,
                    IsDefault = false
                };

                foreach (var entry in savedProfile.KeyAssignments)
                {
                    profile.KeyAssignments[entry.Key] = new MercKeyAssignment
                    {
                        KeyId = entry.Key,
                        OutputKey = entry.Value.OutputKey,
                        Modifiers = entry.Value.Modifiers
                    };
                }

                importedProfiles.Add(profile);
            }

            return importedProfiles;
        }

        private void ReplaceCustomProfiles(
            List<MercProfile> importedProfiles)
        {
            // Preserve the existing protected Default profile.
            MercProfile defaultProfile =
                _profiles.First(p => p.IsDefault);

            // Replace all custom profiles.
            _profiles.Clear();
            _profiles.Add(defaultProfile);

            foreach (MercProfile profile in importedProfiles)
            {
                _profiles.Add(profile);
            }

            // Select Default and refresh the interface.
            ProfileList.SelectedIndex = 0;

            UpdateMoveButtons();
            UpdateAssignmentControls();
            UpdateCurrentAssignment();
            UpdateKeyboardColours();
            UpdateCatalogueSelection();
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
                // Create the serialisable profile data.
                MercProfileFile file = CreateProfileFile();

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

                string? validationError = ValidateProfileFile(file);

                if (validationError != null)
                {
                    MessageBox.Show(
                        validationError,
                        "Invalid Profile File",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);

                    return;
                }

                // Prepare imported profiles before changing the current collection.
                List<MercProfile> importedProfiles =
                    CreateProfilesFromFile(file);

                // Confirm before replacing existing custom profiles.
                MessageBoxResult confirmation = MessageBox.Show(
                    $"Load {importedProfiles.Count} custom profiles?\n\n" +
                    "This will replace all current custom profiles and their assignments.\n\n" +
                    "The protected Default profile will remain unchanged.",
                    "Confirm Load Profiles",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning,
                    MessageBoxResult.No);

                if (confirmation != MessageBoxResult.Yes)
                    return;

                // Replace the current custom profiles.
                ReplaceCustomProfiles(importedProfiles);

                MessageBox.Show(
                    $"{importedProfiles.Count} custom profiles loaded successfully.",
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

        private static string? ValidateProfileFile(MercProfileFile file)
        {
            if (file.FormatVersion != 1)
                return "Unsupported profile format version.";

            if (file.Profiles == null)
                return "The profile list is missing.";
            if (file.Profiles.Count > 8)
            {
                return
                    "The Merc USB Adapter supports a maximum of " +
                    "8 custom profiles.\n\n" +
                    $"This file contains {file.Profiles.Count} profiles.";
            }
            var names = new HashSet<string>(
                StringComparer.OrdinalIgnoreCase);

            var validKeyIds = new HashSet<string>(
                MercKeyDefinitions.All.Select(k => k.Id),
                StringComparer.OrdinalIgnoreCase);

            foreach (MercSavedProfile profile in file.Profiles)
            {
                if (profile == null)
                    return "The file contains an invalid profile entry.";

                if (string.IsNullOrWhiteSpace(profile.Name))
                    return "A profile has an empty name.";

                if (profile.Name.Length > 14)
                    return $"Profile name '{profile.Name}' exceeds 14 characters.";

                // Reject leading or trailing whitespace.
                if (profile.Name != profile.Name.Trim())
                {
                    return
                        $"Profile name '{profile.Name}' contains " +
                        "leading or trailing whitespace.";
                }

                // Reject control characters.
                if (profile.Name.Any(char.IsControl))
                {
                    return
                        $"Profile name '{profile.Name}' contains " +
                        "unsupported control characters.";
                }

                if (profile.Name.Equals(
                    "Default",
                    StringComparison.OrdinalIgnoreCase))
                {
                    return "The protected Default profile cannot be imported.";
                }

                if (!names.Add(profile.Name))
                    return $"Duplicate profile name: {profile.Name}";

                if (profile.KeyAssignments == null)
                    return $"Profile '{profile.Name}' has no assignment collection.";

                foreach (var assignment in profile.KeyAssignments)
                {
                    if (!validKeyIds.Contains(assignment.Key))
                    {
                        return
                            $"Unknown gaming key ID '{assignment.Key}' " +
                            $"in profile '{profile.Name}'.";
                    }

                    if (assignment.Value == null)
                    {
                        return
                            $"Invalid assignment for '{assignment.Key}' " +
                            $"in profile '{profile.Name}'.";
                    }

                    // Match firmware v1.2 output validation.
                    byte outputKey = assignment.Value.OutputKey;
                    byte modifiers = assignment.Value.Modifiers;

                    bool validKey =
                        outputKey >= 0x04 &&
                        outputKey <= 0xA4;

                    bool modifierOnly =
                        outputKey == 0 &&
                        modifiers != 0;

                    if (!validKey && !modifierOnly)
                    {
                        return
                            $"Invalid HID output 0x{outputKey:X2} " +
                            $"for '{assignment.Key}' " +
                            $"in profile '{profile.Name}'.";
                    }
                }
            }

            return null;
        }

        private void ProfileList_SelectionChanged(
            object sender,
            System.Windows.Controls.SelectionChangedEventArgs e)
        {
            // Cancel any active capture when changing profiles.
            if (_isCapturingKey)
            {
                CancelKeyCapture();
            }
            else
            {
                _pendingCustomCapture = null;

                if (CaptureKeyButton != null)
                {
                    CaptureKeyButton.Content = "Capture Key";
                }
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

        private void TestMprfEncoding()
        {
            try
            {
                byte[] payload = MercMprfEncoder.Encode(_profiles);

                string hex = Convert.ToHexString(payload);

                MessageBox.Show(
                    $"Payload length: {payload.Length} bytes\n\n" +
                    $"Hexadecimal data:\n{hex}",
                    "MPRF Encoding Test",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.Message,
                    "MPRF Encoding Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
        private void ExportFirmware_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                // Build a temporary file model for validation.
                MercProfileFile validationFile = CreateProfileFile();

                // Reject invalid profiles before generating firmware.
                string? validationError =
                    ValidateProfileFile(validationFile);

                if (validationError != null)
                {
                    MessageBox.Show(
                        validationError,
                        "Firmware Export Validation",
                        MessageBoxButton.OK,
                        MessageBoxImage.Warning);

                    return;
                }

                // Generate only after validation succeeds.
                string firmwareHeader =
                    MercFirmwareExporter.Generate(_profiles);

                var dialog = new SaveFileDialog
                {
                    Title = "Export Firmware Profiles",
                    Filter = "C++ Header Files (*.h)|*.h",
                    DefaultExt = ".h",
                    AddExtension = true,
                    FileName = "Profiles.h"
                };

                if (dialog.ShowDialog() != true)
                    return;

                string outputPath = dialog.FileName;
                string temporaryPath = outputPath + ".tmp";

                try
                {
                    // Write the complete header before replacing the destination.
                    File.WriteAllText(temporaryPath, firmwareHeader);

                    if (File.Exists(outputPath))
                    {
                        File.Replace(
                            temporaryPath,
                            outputPath,
                            null);
                    }
                    else
                    {
                        File.Move(
                            temporaryPath,
                            outputPath);
                    }
                }
                finally
                {
                    if (File.Exists(temporaryPath))
                        File.Delete(temporaryPath);
                }

                MessageBox.Show(
                    "Firmware profile configuration exported successfully.",
                    "Export Complete",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Unable to export firmware profiles:\n{ex.Message}",
                    "Export Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }

        private void MercKeyboard_KeySelected(
        object? sender,
        string keyId)
            {
                // Discard any unapplied capture when selecting another Merc key.
                _pendingCustomCapture = null;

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
            _updatingCatalogueSelection = true;

            try
                {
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
            finally
            {
                _updatingCatalogueSelection = false;
            }
        }

        private void CatalogueAssignmentCombo_SelectionChanged(
        object sender,
        SelectionChangedEventArgs e)
            {
            if (_isCapturingKey || _updatingCatalogueSelection)
                return;

            if (CatalogueAssignmentCombo.SelectedItem == null)
                    return;

                _pendingCustomCapture = null;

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

                CaptureKeyButton.Content = "Unsupported key";
                CaptureKeyButton.IsEnabled = true;

                return;
            }

            // Capture the currently held modifiers.
            byte modifiers = GetCapturedModifiers();

            // Find the matching key and modifier combination.
            MercAssignmentOption? capturedOption =
                MercAssignmentCatalogue.Find(hidKey.Value, modifiers);

            if (capturedOption == null)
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
            AssignmentCategoryCombo.SelectedItem = capturedOption.Category;
            CatalogueAssignmentCombo.SelectedItem = capturedOption;

            CaptureKeyButton.Content = $"Captured: {capturedOption.Name}";

            _isCapturingKey = false;
            CaptureKeyButton.IsEnabled = true;
        }

        private void CancelKeyCapture()
        {
            _isCapturingKey = false;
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