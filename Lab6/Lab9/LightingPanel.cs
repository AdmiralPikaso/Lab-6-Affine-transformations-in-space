using System.Drawing;
using Lab6.Geometry;
using Lab6.Rendering;

namespace Lab6.Lab9;

public sealed class LightingPanel : UserControl
{
    private readonly Scene scene;

    private readonly CheckBox modeCheck = new CheckBox
    {
        Text = "Включить освещение",
        AutoSize = false,
    };
    private readonly NumericUpDown lightX = Number(2.5m);
    private readonly NumericUpDown lightY = Number(3.0m);
    private readonly NumericUpDown lightZ = Number(4.0m);
    private readonly CheckBox vertexNormalsCheck = new CheckBox
    {
        Text = "Показывать нормали вершин",
        AutoSize = false,
    };
    private readonly Button colorButton = new Button();
    private readonly Label lightLabel = new Label();
    private readonly ComboBox shadingChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private static readonly RenderMode[] ShadingModes = { RenderMode.Lighting, RenderMode.Gouraud, RenderMode.PhongToon };

    private bool syncing;

    public LightingPanel(Scene scene)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        Name = nameof(LightingPanel);
        Size = new Size(270, 356);
        Margin = new Padding(3, 0, 3, 8);

        GroupBox group = Group("9. Освещение", 0, 350);

        modeCheck.SetBounds(10, 20, 243, 22);
        group.Controls.Add(modeCheck);

        AddLabel(group, "Положение источника света", 10, 48);
        AddLabels(group, 68);
        lightX.SetBounds(10, 86, 77, 25);
        lightY.SetBounds(92, 86, 77, 25);
        lightZ.SetBounds(174, 86, 77, 25);
        group.Controls.AddRange(new Control[] { lightX, lightY, lightZ });

        var applyButton = new Button
        {
            Text = "Применить источник света",
            Bounds = new Rectangle(10, 118, 243, 27),
        };
        applyButton.Click += (_, _) => ApplyLight();
        group.Controls.Add(applyButton);

        AddLabel(group, "Цвет объекта", 10, 156);
        colorButton.Bounds = new Rectangle(130, 152, 123, 27);
        colorButton.UseVisualStyleBackColor = false;
        colorButton.FlatStyle = FlatStyle.Flat;
        colorButton.FlatAppearance.BorderColor = SystemColors.ControlDark;
        colorButton.Click += (_, _) => ChooseColor();
        group.Controls.Add(colorButton);

        vertexNormalsCheck.SetBounds(10, 190, 243, 22);
        group.Controls.Add(vertexNormalsCheck);

        lightLabel.AutoSize = false;
        lightLabel.SetBounds(10, 218, 243, 18);
        lightLabel.ForeColor = SystemColors.GrayText;
        group.Controls.Add(lightLabel);

        AddLabel(group, "Затенение", 10, 244);
        shadingChoice.Items.AddRange(ShadingModes.Select(mode => mode.DisplayName()).ToArray());
        shadingChoice.SelectedIndex = 0;
        shadingChoice.SetBounds(10, 265, 243, 25);
        group.Controls.Add(shadingChoice);
        shadingChoice.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing)
                scene.RenderMode = ShadingModes[shadingChoice.SelectedIndex];
        };

        var resetButton = new Button
        {
            Text = "Сброс света",
            Bounds = new Rectangle(10, 306, 243, 27),
        };
        resetButton.Click += (_, _) => ResetLight();
        group.Controls.Add(resetButton);

        modeCheck.CheckedChanged += (_, _) =>
        {
            if (syncing)
                return;
            scene.RenderMode = modeCheck.Checked ? ShadingModes[shadingChoice.SelectedIndex] : RenderMode.Wireframe;
        };

        vertexNormalsCheck.CheckedChanged += (_, _) =>
        {
            if (!syncing)
                scene.ShowVertexNormals = vertexNormalsCheck.Checked;
        };

        scene.Changed += SceneChanged;
        Disposed += (_, _) => scene.Changed -= SceneChanged;
        SyncFromScene();
    }

    private void SceneChanged(object sender, EventArgs e) => SyncFromScene();

    private void SyncFromScene()
    {
        syncing = true;
        int index = Array.IndexOf(ShadingModes, scene.RenderMode);
        modeCheck.Checked = index >= 0;
        if (index >= 0)
            shadingChoice.SelectedIndex = index;
        vertexNormalsCheck.Checked = scene.ShowVertexNormals;

        if (!AnyInputFocused())
        {
            lightX.Value = ClampCoordinate(scene.LightPosition.X);
            lightY.Value = ClampCoordinate(scene.LightPosition.Y);
            lightZ.Value = ClampCoordinate(scene.LightPosition.Z);
        }

        lightLabel.Text = $"Свет: ({scene.LightPosition.X:0.##}; " +
                          $"{scene.LightPosition.Y:0.##}; {scene.LightPosition.Z:0.##})";
        UpdateColorButton();
        syncing = false;
    }

    private bool AnyInputFocused() =>
        lightX.Focused || lightY.Focused || lightZ.Focused;

    private void ApplyLight()
    {
        try
        {
            scene.LightPosition = new Point3D(
                (double)lightX.Value,
                (double)lightY.Value,
                (double)lightZ.Value);
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "Неверный источник света",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ResetLight()
    {
        scene.LightPosition = new Point3D(2.5, 3.0, 4.0);
    }

    private void ChooseColor()
    {
        using var dialog = new ColorDialog
        {
            Color = scene.ObjectColor,
            FullOpen = true,
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
            scene.ObjectColor = dialog.Color;
    }

    private void UpdateColorButton()
    {
        Color color = scene.ObjectColor;
        colorButton.BackColor = color;
        colorButton.Text = $"#{color.R:X2}{color.G:X2}{color.B:X2}";
        colorButton.ForeColor = Luminance(color) > 140 ? Color.Black : Color.White;
    }

    private static double Luminance(Color color) =>
        0.299 * color.R + 0.587 * color.G + 0.114 * color.B;

    private static decimal ClampCoordinate(double value) =>
        (decimal)Math.Clamp(value, -10000.0, 10000.0);

    private GroupBox Group(string caption, int top, int height)
    {
        var group = new GroupBox { Text = caption, Bounds = new Rectangle(0, top, 263, height) };
        Controls.Add(group);
        return group;
    }

    private static NumericUpDown Number(decimal value) => new NumericUpDown
    {
        DecimalPlaces = 2,
        Minimum = -10000,
        Maximum = 10000,
        Increment = 0.5m,
        Value = value,
        TextAlign = HorizontalAlignment.Center,
    };

    private static void AddLabel(Control parent, string text, int x, int y) =>
        parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });

    private static void AddLabels(Control parent, int top)
    {
        AddLabel(parent, "X", 10, top);
        AddLabel(parent, "Y", 92, top);
        AddLabel(parent, "Z", 174, top);
    }
}
