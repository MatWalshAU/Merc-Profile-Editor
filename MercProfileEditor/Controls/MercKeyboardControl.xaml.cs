using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Collections.Generic;
using MercProfileEditor.Models;
using System.Linq;


namespace MercProfileEditor.Controls
{
    public partial class MercKeyboardControl : UserControl
    {
        private Shape? _selectedShape;
        private Brush? _originalStroke;
        private double _originalStrokeThickness;
        private readonly Dictionary<string, Brush> _originalFills = new();
        public string? SelectedKeyId { get; private set; }
        public event EventHandler<string>? KeySelected;

        public MercKeyboardControl()
        {
            InitializeComponent();
        }

        private void KeyboardCanvas_MouseLeftButtonDown(
            object sender,
            MouseButtonEventArgs e)
        {
            DependencyObject? element =
                e.OriginalSource as DependencyObject;

            // Find the clicked key shape.
            while (element != null && element is not Shape)
            {
                element = VisualTreeHelper.GetParent(element);
            }

            if (element is not Shape clickedShape)
                return;

            // Only accept named gaming keys.
            if (string.IsNullOrEmpty(clickedShape.Name) ||
                !clickedShape.Name.StartsWith("G_"))
                return;

            // Restore the previously selected key.
            if (_selectedShape != null)
            {
                _selectedShape.Stroke = _originalStroke;
                _selectedShape.StrokeThickness =
                    _originalStrokeThickness;
            }

            // Remember the original appearance.
            _selectedShape = clickedShape;
            _originalStroke = clickedShape.Stroke;
            _originalStrokeThickness =
                clickedShape.StrokeThickness;

            // Highlight the selected key.
            clickedShape.Stroke = Brushes.DeepSkyBlue;
            clickedShape.StrokeThickness = 8;

            SelectedKeyId = clickedShape.Name;

            // Notify the main window that a key was selected.
            KeySelected?.Invoke(this, SelectedKeyId);

            e.Handled = true;
        }
        public void SetCustomisedKeys(IEnumerable<string> customisedKeyIds)
        {
            HashSet<string> customisedKeys =
                new(customisedKeyIds, StringComparer.OrdinalIgnoreCase);

            // Find the key shapes in the control.
            foreach (var keyId in MercKeyDefinitions.All.Select(k => k.Id))
            {
                if (FindName(keyId) is not Shape shape)
                    continue;

                // Preserve each key's original fill.
                if (!_originalFills.ContainsKey(keyId))
                {
                    _originalFills[keyId] = shape.Fill;
                }

                // Apply customisation colour or restore original fill.
                shape.Fill = customisedKeys.Contains(keyId)
                    ? Brushes.LightSteelBlue
                    : _originalFills[keyId];
            }
        }
    }
}