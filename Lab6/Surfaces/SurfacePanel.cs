using System.Drawing;
using Lab6.Geometry;

namespace Lab6.Surfaces;

public sealed class SurfacePanel : UserControl
{
    private const int MaxDivisions = 100;

    private static readonly (string Title, Func<double, double, double> Evaluate)[] Functions =
    {
        ("sin(x) · cos(y)", (x, y) => Math.Sin(x) * Math.Cos(y)),
        ("x² + y²", (x, y) => x * x + y * y),
        ("x² − y²", (x, y) => x * x - y * y),
        ("sin(x² + y²)", (x, y) => Math.Sin(x * x + y * y)),
        ("exp(−x² − y²)", (x, y) => Math.Exp(-x * x - y * y)),
    };

    private readonly Scene scene;
    private readonly Action modelBuilt;
    private readonly ComboBox functionChoice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly NumericUpDown xMinimum = Number(-1, -10000, 10000);
    private readonly NumericUpDown xMaximum = Number(1, -10000, 10000);
    private readonly NumericUpDown yMinimum = Number(-1, -10000, 10000);
    private readonly NumericUpDown yMaximum = Number(1, -10000, 10000);
    private readonly NumericUpDown xDivisions = Number(20, 1, MaxDivisions, 0);
    private readonly NumericUpDown yDivisions = Number(20, 1, MaxDivisions, 0);

    public SurfacePanel(Scene scene, Action modelBuilt = null)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        this.modelBuilt = modelBuilt;
        Name = nameof(SurfacePanel);
        Size = new Size(270, 254);
        Margin = new Padding(3, 0, 3, 8);

        var group = new GroupBox
        {
            Text = "График z = f(x, y)",
            Bounds = new Rectangle(0, 0, 263, 250),
        };
        Controls.Add(group);

        AddLabel(group, "Функция", 12, 22);
        functionChoice.SetBounds(12, 42, 238, 25);
        functionChoice.Items.AddRange(Functions.Select(function => function.Title).ToArray());
        functionChoice.SelectedIndex = 0;
        group.Controls.Add(functionChoice);

        AddLabel(group, "От", 35, 80);
        AddLabel(group, "До", 106, 80);
        AddLabel(group, "Разбиений", 177, 80);
        AddRangeRow(group, "X", 101, xMinimum, xMaximum, xDivisions);
        AddRangeRow(group, "Y", 136, yMinimum, yMaximum, yDivisions);

        var buildButton = new Button
        {
            Text = "Построить поверхность",
            Bounds = new Rectangle(12, 177, 238, 30),
        };
        buildButton.Click += (_, _) => BuildModel();
        group.Controls.Add(buildButton);

        var saveHint = new Label
        {
            Text = "Сохранение: «Сохранить OBJ…»",
            Bounds = new Rectangle(12, 218, 238, 20),
            ForeColor = SystemColors.GrayText,
        };
        group.Controls.Add(saveHint);
    }

    public static Polyhedron BuildSurface(int functionIndex,
        double x0, double x1, double y0, double y1, int divisionsX, int divisionsY)
    {
        if (functionIndex < 0 || functionIndex >= Functions.Length)
            throw new ArgumentOutOfRangeException(nameof(functionIndex), "Выберите функцию.");
        if (new[] { x0, x1, y0, y1 }.Any(value => !double.IsFinite(value)))
            throw new ArgumentException("Границы диапазонов должны быть конечными числами.");
        if (x0 >= x1 || y0 >= y1)
            throw new ArgumentException("Начало каждого диапазона должно быть меньше его конца.");
        if (divisionsX < 1 || divisionsX > MaxDivisions || divisionsY < 1 || divisionsY > MaxDivisions)
            throw new ArgumentException($"Количество разбиений по каждой оси должно быть от 1 до {MaxDivisions}.");

        var function = Functions[functionIndex];
        int rowLength = divisionsY + 1;
        var vertices = new List<Point3D>((divisionsX + 1) * rowLength);
        for (int i = 0; i <= divisionsX; i++)
        {
            double x = x0 * (1 - (double)i / divisionsX) + x1 * ((double)i / divisionsX);
            for (int j = 0; j <= divisionsY; j++)
            {
                double y = y0 * (1 - (double)j / divisionsY) + y1 * ((double)j / divisionsY);
                double z = function.Evaluate(x, y);
                if (!double.IsFinite(z))
                    throw new ArgumentException("Функция даёт некорректное значение в заданном диапазоне.");
                vertices.Add(new Point3D(x, y, z));
            }
        }

        var faces = new List<Face>(2 * divisionsX * divisionsY);
        for (int i = 0; i < divisionsX; i++)
        {
            for (int j = 0; j < divisionsY; j++)
            {
                int a = i * rowLength + j;
                int b = a + rowLength;
                faces.Add(new Face(a, b, b + 1));
                faces.Add(new Face(a, b + 1, a + 1));
            }
        }

        return new Polyhedron($"График {function.Title}", vertices, faces);
    }

    private void BuildModel()
    {
        try
        {
            ValidateChildren();
            Polyhedron model = BuildSurface(functionChoice.SelectedIndex,
                (double)xMinimum.Value, (double)xMaximum.Value,
                (double)yMinimum.Value, (double)yMaximum.Value,
                (int)xDivisions.Value, (int)yDivisions.Value);
            scene.SetModel(model);
            modelBuilt?.Invoke();
        }
        catch (ArgumentException ex)
        {
            MessageBox.Show(this, ex.Message, "Не удалось построить поверхность",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static NumericUpDown Number(decimal value, decimal minimum, decimal maximum, int decimals = 2) => new NumericUpDown
    {
        Minimum = minimum,
        Maximum = maximum,
        DecimalPlaces = decimals,
        Increment = 1,
        Value = value,
        TextAlign = HorizontalAlignment.Center,
    };

    private static void AddRangeRow(Control group, string axis, int top,
        NumericUpDown minimum, NumericUpDown maximum, NumericUpDown divisions)
    {
        AddLabel(group, axis, 12, top + 5);
        minimum.SetBounds(35, top, 64, 25);
        maximum.SetBounds(106, top, 64, 25);
        divisions.SetBounds(177, top, 73, 25);
        group.Controls.AddRange(new Control[] { minimum, maximum, divisions });
    }

    private static void AddLabel(Control parent, string text, int x, int y) =>
        parent.Controls.Add(new Label { Text = text, AutoSize = true, Location = new Point(x, y) });
}
