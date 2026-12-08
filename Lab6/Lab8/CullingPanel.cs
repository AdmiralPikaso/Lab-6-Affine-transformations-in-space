using System.Drawing;
using Lab6.Geometry;
using Lab6.Rendering;

namespace Lab6.Lab8;

/// <summary>
/// Человек 1: отсечение нелицевых граней и управление вектором обзора.
/// </summary>
public sealed class CullingPanel : UserControl
{
    private readonly Scene scene;

    private readonly CheckBox modeCheck = new CheckBox
    {
        Text = "Включить отсечение нелицевых граней",
        AutoSize = false,
    };
    private readonly NumericUpDown viewX = Number(0);
    private readonly NumericUpDown viewY = Number(0);
    private readonly NumericUpDown viewZ = Number(1);
    private readonly CheckBox normalsCheck = new CheckBox
    {
        Text = "Показывать нормали граней",
        AutoSize = false,
    };
    private readonly Label directionLabel = new Label();

    private bool syncing;

    public CullingPanel(Scene scene)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        Name = nameof(CullingPanel);
        Size = new Size(270, 246);
        Margin = new Padding(3, 0, 3, 8);

        GroupBox group = Group("8. Отсечение нелицевых граней", 0, 240);

        modeCheck.SetBounds(10, 20, 243, 22);
        group.Controls.Add(modeCheck);

        AddLabel(group, "Вектор обзора (от объекта к наблюдателю)", 10, 48);
        AddLabel(group, "X", 10, 68);
        AddLabel(group, "Y", 94, 68);
        AddLabel(group, "Z", 178, 68);
        viewX.SetBounds(10, 86, 77, 25);
        viewY.SetBounds(92, 86, 77, 25);
        viewZ.SetBounds(174, 86, 77, 25);
        group.Controls.AddRange(new Control[] { viewX, viewY, viewZ });

        var applyButton = new Button
        {
            Text = "Применить вектор",
            Bounds = new Rectangle(10, 118, 160, 27),
        };
        applyButton.Click += (_, _) => ApplyViewDirection();
        group.Controls.Add(applyButton);

        var resetButton = new Button
        {
            Text = "Сброс",
            Bounds = new Rectangle(176, 118, 77, 27),
        };
        resetButton.Click += (_, _) => ResetViewDirection();
        group.Controls.Add(resetButton);

        normalsCheck.SetBounds(10, 152, 243, 22);
        group.Controls.Add(normalsCheck);

        directionLabel.AutoSize = false;
        directionLabel.SetBounds(10, 178, 243, 16);
        directionLabel.Font = new Font("Segoe UI", 8.2f);
        directionLabel.ForeColor = SystemColors.GrayText;
        group.Controls.Add(directionLabel);

        var hint = new Label
        {
            Text = "В перспективной проекции отсечение учитывает положение глаза; " +
                   "в параллельных — заданный вектор обзора.",
            Bounds = new Rectangle(10, 196, 243, 36),
            Font = new Font("Segoe UI", 8.2f),
            ForeColor = SystemColors.GrayText,
        };
        group.Controls.Add(hint);

        modeCheck.CheckedChanged += (_, _) =>
        {
            if (syncing)
                return;
            scene.RenderMode = modeCheck.Checked ? RenderMode.BackFaceCulling : RenderMode.Wireframe;
        };

        normalsCheck.CheckedChanged += (_, _) =>
        {
            if (!syncing)
                scene.ShowNormals = normalsCheck.Checked;
        };

        scene.Changed += SceneChanged;
        Disposed += (_, _) => scene.Changed -= SceneChanged;
        SyncFromScene();
    }

    private void SceneChanged(object sender, EventArgs e) => SyncFromScene();

    private void SyncFromScene()
    {
        syncing = true;
        modeCheck.Checked = scene.RenderMode == RenderMode.BackFaceCulling;
        normalsCheck.Checked = scene.ShowNormals;
        viewX.Value = Clamp(scene.ViewDirection.X);
        viewY.Value = Clamp(scene.ViewDirection.Y);
        viewZ.Value = Clamp(scene.ViewDirection.Z);
        directionLabel.Text = $"Текущий: ({scene.ViewDirection.X:0.###}; " +
                              $"{scene.ViewDirection.Y:0.###}; {scene.ViewDirection.Z:0.###})";
        syncing = false;
    }

    private void ApplyViewDirection()
    {
        try
        {
            var direction = new Point3D(
                (double)viewX.Value,
                (double)viewY.Value,
                (double)viewZ.Value);
            if (direction.Length < 1e-9)
            {
                MessageBox.Show(this, "Вектор обзора не должен быть нулевым.",
                    "Неверный вектор", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            scene.ViewDirection = direction;
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "Неверный вектор",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ResetViewDirection() => scene.ViewDirection = new Point3D(0, 0, 1);

    private static decimal Clamp(double value) =>
        (decimal)Math.Clamp(value, -1.0, 1.0);

    private GroupBox Group(string caption, int top, int height)
    {
        var group = new GroupBox { Text = caption, Bounds = new Rectangle(0, top, 263, height) };
        Controls.Add(group);
        return group;
    }

    private static NumericUpDown Number(decimal value) => new NumericUpDown
    {
        DecimalPlaces = 3,
        Minimum = -1,
        Maximum = 1,
        Increment = 0.1m,
        Value = value,
        TextAlign = HorizontalAlignment.Center,
    };

    private static void AddLabel(Control parent, string text, int x, int y) =>
        parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });
}
