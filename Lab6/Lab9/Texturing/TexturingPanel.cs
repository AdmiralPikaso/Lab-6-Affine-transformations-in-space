using System.Drawing;
using Lab6.Geometry;
using Lab6.Rendering;
using Lab6.Transformations;

namespace Lab6.Lab9.Texturing;

public sealed class TexturingPanel : UserControl
{
    private static readonly TextureFiltering[] FilteringModes =
    {
        TextureFiltering.Bilinear,
        TextureFiltering.Nearest,
    };

    private static readonly TexturePattern[] Patterns = Enum.GetValues<TexturePattern>();

    private readonly Scene scene;
    private readonly Action clearPolyhedronSelection;

    private readonly CheckBox enabledCheck = new CheckBox
    {
        Text = "Включить текстурирование",
        AutoSize = false,
    };

    private readonly ComboBox patternChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button loadButton = new Button();
    private readonly Label textureLabel = new Label();
    private readonly ComboBox filteringChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };

    private readonly NumericUpDown shiftX = Number(0);
    private readonly NumericUpDown shiftY = Number(0);
    private readonly NumericUpDown shiftZ = Number(0);
    private readonly ComboBox rotationAxis = Choice("X", "Y", "Z");
    private readonly NumericUpDown rotationAngle = Number(30);
    private readonly NumericUpDown scaleX = Number(1);
    private readonly NumericUpDown scaleY = Number(1);
    private readonly NumericUpDown scaleZ = Number(1);

    private bool syncing;

    public TexturingPanel(Scene scene, Action clearPolyhedronSelection = null)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        this.clearPolyhedronSelection = clearPolyhedronSelection;

        Name = nameof(TexturingPanel);
        Size = new Size(270, 660);
        Margin = new Padding(3, 0, 3, 8);

        GroupBox textureGroup = Group("11. Текстурирование", 0, 300);
        enabledCheck.SetBounds(10, 20, 243, 22);
        textureGroup.Controls.Add(enabledCheck);

        AddLabel(textureGroup, "Узор текстуры", 10, 48);
        patternChoice.Items.AddRange(Patterns.Select(pattern => pattern.DisplayName()).ToArray());
        patternChoice.SelectedIndex = 0;
        patternChoice.SetBounds(10, 66, 243, 25);
        textureGroup.Controls.Add(patternChoice);

        loadButton.Text = "Загрузить изображение…";
        loadButton.SetBounds(10, 98, 243, 27);
        textureGroup.Controls.Add(loadButton);

        textureLabel.AutoSize = false;
        textureLabel.SetBounds(10, 128, 243, 16);
        textureLabel.Font = new Font("Segoe UI", 8.2f);
        textureLabel.ForeColor = SystemColors.GrayText;
        textureGroup.Controls.Add(textureLabel);

        AddLabel(textureGroup, "Фильтрация", 10, 148);
        filteringChoice.Items.AddRange(FilteringModes.Select(mode => mode.DisplayName()).ToArray());
        filteringChoice.SelectedIndex = 0;
        filteringChoice.SetBounds(10, 166, 243, 25);
        textureGroup.Controls.Add(filteringChoice);

        AddLabel(textureGroup, "Демонстрация: правильные многогранники", 10, 198);
        AddDemoButton(textureGroup, "Тетраэдр", 10, PolyhedronKind.Tetrahedron);
        AddDemoButton(textureGroup, "Куб", 92, PolyhedronKind.Hexahedron);
        AddDemoButton(textureGroup, "Октаэдр", 174, PolyhedronKind.Octahedron);

        var hint = new Label
        {
            Text = "UV-координаты заданы каждому углу грани и интерполируются " +
                   "при растеризации; нелицевые грани отсекаются.",
            Bounds = new Rectangle(10, 252, 243, 40),
            Font = new Font("Segoe UI", 8f),
            ForeColor = SystemColors.GrayText,
        };
        textureGroup.Controls.Add(hint);

        GroupBox transformGroup = Group("Преобразования текстурированного объекта", 306, 330);
        AddLabel(transformGroup, "Смещение", 10, 20);
        AddLabels(transformGroup, 38);
        shiftX.SetBounds(10, 56, 77, 25);
        shiftY.SetBounds(92, 56, 77, 25);
        shiftZ.SetBounds(174, 56, 77, 25);
        transformGroup.Controls.AddRange(new Control[] { shiftX, shiftY, shiftZ });
        AddButton(transformGroup, "Сместить", 88, () =>
            AffineTransformations.Translation((double)shiftX.Value, (double)shiftY.Value, (double)shiftZ.Value));

        AddLabel(transformGroup, "Поворот вокруг оси", 10, 120);
        AddLabel(transformGroup, "Ось", 10, 138);
        AddLabel(transformGroup, "Угол, °", 130, 138);
        rotationAxis.SetBounds(10, 156, 104, 25);
        rotationAngle.SetBounds(130, 156, 116, 25);
        transformGroup.Controls.Add(rotationAxis);
        transformGroup.Controls.Add(rotationAngle);
        AddButton(transformGroup, "Повернуть", 188, () =>
            AffineTransformations.Rotation((CoordinateAxis)rotationAxis.SelectedIndex, (double)rotationAngle.Value));

        AddLabel(transformGroup, "Масштаб", 10, 220);
        AddLabels(transformGroup, 238);
        scaleX.SetBounds(10, 256, 77, 25);
        scaleY.SetBounds(92, 256, 77, 25);
        scaleZ.SetBounds(174, 256, 77, 25);
        transformGroup.Controls.AddRange(new Control[] { scaleX, scaleY, scaleZ });
        AddButton(transformGroup, "Масштабировать от центра", 288, () =>
            AffineTransformations.ScalingAroundCenter(scene.Model,
                (double)scaleX.Value, (double)scaleY.Value, (double)scaleZ.Value));

        enabledCheck.CheckedChanged += (_, _) =>
        {
            if (syncing)
                return;

            if (enabledCheck.Checked)
            {
                TextureMapper.EnsureTextureCoordinates(scene.Model);
                scene.RenderMode = RenderMode.Textured;
            }
            else
            {
                scene.RenderMode = RenderMode.Wireframe;
            }
        };

        patternChoice.SelectedIndexChanged += (_, _) =>
        {
            if (syncing)
                return;
            TexturePattern pattern = Patterns[patternChoice.SelectedIndex];
            using Bitmap bitmap = TextureGenerator.Create(pattern);
            ApplyTexture(bitmap);
        };

        loadButton.Click += (_, _) => LoadTexture();

        filteringChoice.SelectedIndexChanged += (_, _) =>
        {
            if (!syncing)
                scene.TextureFiltering = FilteringModes[filteringChoice.SelectedIndex];
        };

        scene.Changed += SceneChanged;
        Disposed += (_, _) => scene.Changed -= SceneChanged;
        SyncFromScene();
    }

    private void AddDemoButton(Control parent, string caption, int x, PolyhedronKind kind)
    {
        var button = new Button
        {
            Text = caption,
            Bounds = new Rectangle(x, 218, 77, 27),
        };
        button.Click += (_, _) => ShowDemo(kind);
        parent.Controls.Add(button);
    }

    private void ShowDemo(PolyhedronKind kind)
    {
        Polyhedron model = PolyhedronFactory.Create(kind);
        TextureMapper.AssignTextureCoordinates(model);
        scene.SetModel(model);
        clearPolyhedronSelection?.Invoke();

        scene.ShowNormals = false;
        scene.ShowVertexNormals = false;
        scene.TexturingEnabled = true;
    }

    private void LoadTexture()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Открыть текстуру",
            Filter = "Изображения (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp|Все файлы (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            using var loaded = new Bitmap(dialog.FileName);
            ApplyTexture(loaded);
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or OutOfMemoryException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось загрузить текстуру",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void ApplyTexture(Bitmap bitmap)
    {
        scene.Texture = bitmap;
        if (scene.RenderMode != RenderMode.Textured)
            scene.TexturingEnabled = true;
    }

    private void AddButton(GroupBox group, string caption, int y, Func<Matrix4> getMatrix)
    {
        var button = new Button
        {
            Text = caption,
            Bounds = new Rectangle(10, y, 243, 27),
        };
        button.Click += (_, _) =>
        {
            try
            {
                AffineTransformations.Apply(scene, getMatrix());
                if (scene.RenderMode != RenderMode.Textured)
                    scene.TexturingEnabled = true;
            }
            catch (Exception ex) when (ex is ArgumentException or OverflowException)
            {
                MessageBox.Show(this, ex.Message, "Невозможно применить преобразование",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        };
        group.Controls.Add(button);
    }

    private void SceneChanged(object sender, EventArgs e) => SyncFromScene();

    private void SyncFromScene()
    {
        syncing = true;
        try
        {
            enabledCheck.Checked = scene.RenderMode == RenderMode.Textured;

            int filterIndex = Array.IndexOf(FilteringModes, scene.TextureFiltering);
            if (filterIndex >= 0 && filteringChoice.SelectedIndex != filterIndex)
                filteringChoice.SelectedIndex = filterIndex;

            textureLabel.Text = $"Текстура: {scene.Texture.Width} × {scene.Texture.Height} px";
        }
        finally
        {
            syncing = false;
        }
    }

    private GroupBox Group(string caption, int top, int height)
    {
        var group = new GroupBox { Text = caption, Bounds = new Rectangle(0, top, 263, height) };
        Controls.Add(group);
        return group;
    }

    private static NumericUpDown Number(decimal value) => new NumericUpDown
    {
        DecimalPlaces = 2,
        Minimum = -1000,
        Maximum = 1000,
        Increment = 0.25m,
        Value = value,
        TextAlign = HorizontalAlignment.Center,
    };

    private static ComboBox Choice(params string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(items);
        combo.SelectedIndex = 0;
        return combo;
    }

    private static void AddLabel(Control parent, string text, int x, int y) =>
        parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });

    private static void AddLabels(Control parent, int top)
    {
        AddLabel(parent, "X", 10, top);
        AddLabel(parent, "Y", 92, top);
        AddLabel(parent, "Z", 174, top);
    }
}
