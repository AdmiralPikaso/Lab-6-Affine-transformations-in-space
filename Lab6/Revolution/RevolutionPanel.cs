using System.Drawing;
using System.Globalization;
using Lab6.Geometry;
using Lab6.IO;
using Lab6.Transformations;

namespace Lab6.Revolution;

public sealed class RevolutionPanel : UserControl
{
    private readonly Scene scene;
    private readonly Action modelBuilt;

    private readonly DataGridView pointGrid = new DataGridView();
    private readonly ComboBox presetChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly ComboBox axisChoice = Choice("X", "Y", "Z");
    private readonly NumericUpDown segmentsInput = new NumericUpDown
    {
        DecimalPlaces = 0,
        Minimum = RevolutionBuilder.MinSegments,
        Maximum = 360,
        Increment = 1,
        Value = 24,
        TextAlign = HorizontalAlignment.Center,
    };
    private readonly Label angleLabel = new Label();
    private readonly CheckBox normalizeCheck = new CheckBox();

    private static readonly (string Title, Func<Point3D[]> Profile)[] Presets =
    {
        ("Цилиндр", () => new[]
        {
            new Point3D(1, 0, -1),
            new Point3D(1, 0, 1),
        }),
        ("Конус", () => new[]
        {
            new Point3D(1, 0, -1),
            new Point3D(0, 0, 1),
        }),
        ("Усечённый конус", () => new[]
        {
            new Point3D(1, 0, -1),
            new Point3D(0.35, 0, 1),
        }),
        ("Сфера", SphereProfile),
        ("Тор", TorusProfile),
        ("Ваза", () => new[]
        {
            new Point3D(0.15, 0, -1),
            new Point3D(0.55, 0, -0.75),
            new Point3D(0.45, 0, -0.2),
            new Point3D(0.8, 0, 0.35),
            new Point3D(0.35, 0, 1),
        }),
        ("Песочные часы", () => new[]
        {
            new Point3D(0.7, 0, -1),
            new Point3D(0.1, 0, 0),
            new Point3D(0.7, 0, 1),
        }),
    };

    public RevolutionPanel(Scene scene, Action modelBuilt = null)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        this.modelBuilt = modelBuilt;
        Name = nameof(RevolutionPanel);
        Size = new Size(270, 570);
        Margin = new Padding(3, 0, 3, 8);

        ConfigureGrid();

        GroupBox profileGroup = Group("1. Образующая (набор точек)", 0, 266);
        AddLabel(profileGroup, "Шаблон:", 10, 22);
        presetChoice.SetBounds(66, 18, 118, 25);
        foreach ((string title, _) in Presets)
            presetChoice.Items.Add(title);
        presetChoice.SelectedIndex = 0;
        profileGroup.Controls.Add(presetChoice);

        var loadPresetButton = new Button
        {
            Text = "Загрузить",
            Bounds = new Rectangle(188, 17, 65, 27),
        };
        loadPresetButton.Click += (_, _) => LoadPreset();
        profileGroup.Controls.Add(loadPresetButton);

        pointGrid.SetBounds(10, 52, 243, 170);
        profileGroup.Controls.Add(pointGrid);

        AddPointButtons(profileGroup);

        GroupBox axisGroup = Group("2. Ось вращения и разбиения", 272, 100);
        AddLabel(axisGroup, "Ось", 12, 22);
        axisChoice.SetBounds(12, 41, 104, 25);
        axisChoice.SelectedIndex = (int)CoordinateAxis.Z;
        axisGroup.Controls.Add(axisChoice);

        AddLabel(axisGroup, "Разбиений N", 130, 22);
        segmentsInput.SetBounds(130, 41, 116, 25);
        axisGroup.Controls.Add(segmentsInput);

        angleLabel.AutoSize = false;
        angleLabel.SetBounds(12, 72, 240, 18);
        angleLabel.Font = new Font("Segoe UI", 8.2f);
        angleLabel.ForeColor = SystemColors.GrayText;
        axisGroup.Controls.Add(angleLabel);

        GroupBox buildGroup = Group("3. Построение и файл", 378, 128);
        normalizeCheck.Text = "Нормировать: центр в 0, радиус 1";
        normalizeCheck.AutoSize = false;
        normalizeCheck.SetBounds(12, 20, 240, 20);
        normalizeCheck.Checked = true;
        buildGroup.Controls.Add(normalizeCheck);

        var buildButton = new Button
        {
            Text = "Построить фигуру вращения",
            Bounds = new Rectangle(12, 46, 243, 30),
        };
        buildButton.Click += (_, _) => BuildModel();
        buildGroup.Controls.Add(buildButton);

        var saveButton = new Button
        {
            Text = "Сохранить OBJ…",
            Bounds = new Rectangle(12, 86, 118, 27),
        };
        saveButton.Click += (_, _) => SaveModel();
        buildGroup.Controls.Add(saveButton);

        var openButton = new Button
        {
            Text = "Загрузить OBJ…",
            Bounds = new Rectangle(137, 86, 118, 27),
        };
        openButton.Click += (_, _) => LoadModel();
        buildGroup.Controls.Add(openButton);

        var hint = new Label
        {
            Text = "Подсказка: для оси Z удобно задавать точки в плоскости y = 0, x ≥ 0. " +
                   "Шаблоны пересчитываются под выбранную ось.",
            Bounds = new Rectangle(0, 512, 263, 48),
            Font = new Font("Segoe UI", 8.2f),
            ForeColor = SystemColors.GrayText,
        };
        Controls.Add(hint);

        segmentsInput.ValueChanged += (_, _) => UpdateAngleLabel();
        UpdateAngleLabel();

        LoadPreset();
    }

    private void ConfigureGrid()
    {
        pointGrid.AllowUserToAddRows = false;
        pointGrid.AllowUserToDeleteRows = false;
        pointGrid.AllowUserToResizeRows = false;
        pointGrid.RowHeadersVisible = false;
        pointGrid.MultiSelect = false;
        pointGrid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        pointGrid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        pointGrid.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.AutoSize;
        pointGrid.EditMode = DataGridViewEditMode.EditOnEnter;
        pointGrid.BackgroundColor = SystemColors.Window;
        pointGrid.BorderStyle = BorderStyle.FixedSingle;

        pointGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "X",
            Name = "X",
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
        pointGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Y",
            Name = "Y",
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
        pointGrid.Columns.Add(new DataGridViewTextBoxColumn
        {
            HeaderText = "Z",
            Name = "Z",
            SortMode = DataGridViewColumnSortMode.NotSortable,
        });
    }

    private void AddPointButtons(GroupBox group)
    {
        var addButton = new Button { Text = "Добавить", Bounds = new Rectangle(10, 228, 76, 27) };
        addButton.Click += (_, _) => AddPoint();
        group.Controls.Add(addButton);

        var removeButton = new Button { Text = "Удалить", Bounds = new Rectangle(90, 228, 76, 27) };
        removeButton.Click += (_, _) => RemovePoint();
        group.Controls.Add(removeButton);

        var upButton = new Button { Text = "↑", Bounds = new Rectangle(170, 228, 36, 27) };
        upButton.Click += (_, _) => MovePoint(-1);
        group.Controls.Add(upButton);

        var downButton = new Button { Text = "↓", Bounds = new Rectangle(210, 228, 43, 27) };
        downButton.Click += (_, _) => MovePoint(1);
        group.Controls.Add(downButton);
    }

    private void LoadPreset()
    {
        int index = presetChoice.SelectedIndex;
        if (index < 0 || index >= Presets.Length)
            return;

        CoordinateAxis axis = (CoordinateAxis)axisChoice.SelectedIndex;
        Point3D[] local = Presets[index].Profile();

        pointGrid.Rows.Clear();
        foreach (Point3D point in local)
        {
            Point3D mapped = MapToAxis(point, axis);
            pointGrid.Rows.Add(Format(mapped.X), Format(mapped.Y), Format(mapped.Z));
        }
    }

    private void AddPoint()
    {
        int index = pointGrid.Rows.Add(Format(0), Format(0), Format(0));
        pointGrid.CurrentCell = pointGrid.Rows[index].Cells[0];
    }

    private void RemovePoint()
    {
        if (pointGrid.CurrentRow == null)
            return;
        pointGrid.Rows.Remove(pointGrid.CurrentRow);
    }

    private void MovePoint(int delta)
    {
        if (pointGrid.CurrentRow == null)
            return;

        int from = pointGrid.CurrentRow.Index;
        int to = from + delta;
        if (to < 0 || to >= pointGrid.Rows.Count)
            return;

        for (int column = 0; column < pointGrid.Columns.Count; column++)
        {
            object value = pointGrid.Rows[from].Cells[column].Value;
            pointGrid.Rows[from].Cells[column].Value = pointGrid.Rows[to].Cells[column].Value;
            pointGrid.Rows[to].Cells[column].Value = value;
        }

        pointGrid.CurrentCell = pointGrid.Rows[to].Cells[0];
    }

    private void UpdateAngleLabel()
    {
        int segments = (int)segmentsInput.Value;
        double step = 360.0 / segments;
        angleLabel.Text = $"Шаг поворота: 360° / {segments} = {step:0.###}°";
    }

    private void BuildModel()
    {
        try
        {
            List<Point3D> profile = ReadProfile();
            CoordinateAxis axis = (CoordinateAxis)axisChoice.SelectedIndex;
            int segments = (int)segmentsInput.Value;
            string name = $"Фигура вращения {axis}×{segments}";

            Polyhedron model = RevolutionBuilder.Build(name, profile, axis, segments);
            if (normalizeCheck.Checked)
                NormalizeModel(model);

            scene.SetModel(model);
            modelBuilt?.Invoke();
        }
        catch (Exception ex) when (ex is ArgumentException or FormatException or OverflowException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось построить фигуру",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void SaveModel()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Сохранить фигуру вращения",
            Filter = "Wavefront OBJ (*.obj)|*.obj",
            FileName = scene.Model.Name + ".obj",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            ObjSaver.Save(scene.Model, dialog.FileName);
        }
        catch (IOException ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось сохранить OBJ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void LoadModel()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Загрузить модель",
            Filter = "Wavefront OBJ (*.obj)|*.obj|Все файлы (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            scene.SetModel(ObjLoader.Load(dialog.FileName));
            modelBuilt?.Invoke();
        }
        catch (Exception ex) when (ex is FormatException or IOException or ArgumentException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось открыть OBJ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private List<Point3D> ReadProfile()
    {
        pointGrid.EndEdit();

        var points = new List<Point3D>();
        foreach (DataGridViewRow row in pointGrid.Rows)
        {
            if (row.IsNewRow)
                continue;

            int number = row.Index + 1;
            double x = ParseCoordinate(row.Cells[0].Value, number, "X");
            double y = ParseCoordinate(row.Cells[1].Value, number, "Y");
            double z = ParseCoordinate(row.Cells[2].Value, number, "Z");
            points.Add(new Point3D(x, y, z));
        }
        return points;
    }

    private static double ParseCoordinate(object value, int rowNumber, string axis)
    {
        if (value == null || value == DBNull.Value)
            throw new FormatException($"Строка {rowNumber}: не задана координата {axis}.");

        if (value is double number && double.IsFinite(number))
            return number;

        string text = Convert.ToString(value, CultureInfo.CurrentCulture)?.Trim() ?? string.Empty;
        if (text.Length == 0)
            throw new FormatException($"Строка {rowNumber}: не задана координата {axis}.");

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.CurrentCulture, out double result)
            && double.IsFinite(result))
            return result;

        if (double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result)
            && double.IsFinite(result))
            return result;

        throw new FormatException(
            $"Строка {rowNumber}: некорректное значение \"{text}\" для координаты {axis}.");
    }

    private static void NormalizeModel(Polyhedron model)
    {
        Point3D center = model.Center();
        model.Apply(AffineTransformations.Translation(-center.X, -center.Y, -center.Z));

        double radius = model.Vertices.Max(v => v.Length);
        if (radius > 1e-12)
            model.Apply(AffineTransformations.Scaling(1 / radius, 1 / radius, 1 / radius));
    }

    private static Point3D MapToAxis(Point3D local, CoordinateAxis axis) => axis switch
    {
        CoordinateAxis.X => new Point3D(local.Z, local.X, 0),
        CoordinateAxis.Y => new Point3D(local.X, local.Z, 0),
        _ => new Point3D(local.X, 0, local.Z),
    };

    private static string Format(double value) =>
        value.ToString("0.###", CultureInfo.CurrentCulture);

    private static Point3D[] SphereProfile()
    {
        const int steps = 16;
        var points = new Point3D[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            double t = -Math.PI / 2 + Math.PI * i / steps;
            double x = Math.Cos(t);
            double z = Math.Sin(t);
            if (i == 0)
            {
                x = 0;
                z = -1;
            }
            else if (i == steps)
            {
                x = 0;
                z = 1;
            }
            points[i] = new Point3D(x, 0, z);
        }
        return points;
    }

    private static Point3D[] TorusProfile()
    {
        const int steps = 24;
        const double major = 1.0;
        const double minor = 0.35;

        var points = new Point3D[steps + 1];
        for (int i = 0; i <= steps; i++)
        {
            double t = 2 * Math.PI * i / steps;
            points[i] = new Point3D(major + minor * Math.Cos(t), 0, minor * Math.Sin(t));
        }
        return points;
    }

    private GroupBox Group(string caption, int top, int height)
    {
        var group = new GroupBox { Text = caption, Bounds = new Rectangle(0, top, 263, height) };
        Controls.Add(group);
        return group;
    }

    private static ComboBox Choice(params string[] items)
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
        combo.Items.AddRange(items);
        combo.SelectedIndex = 0;
        return combo;
    }

    private static void AddLabel(Control parent, string text, int x, int y)
    {
        var label = new Label { Text = text, AutoSize = true, Location = new Point(x, y) };
        parent.Controls.Add(label);
    }
}