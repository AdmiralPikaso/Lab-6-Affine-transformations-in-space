using System.Drawing;
using Lab6.Geometry;
using Lab6.Rendering;

namespace Lab6.Cameras;

public sealed class CameraPanel : UserControl
{
    private readonly Scene scene;
    private readonly System.Windows.Forms.Timer timer = new() { Interval = 30 };
    private bool syncing;
    private Polyhedron lastModel;

    private readonly CheckBox enabledCheck = new CheckBox
    {
        Text = "Вид с камеры (перспектива)",
        AutoSize = false,
    };

    private readonly CheckBox showCameraCheck = new CheckBox
    {
        Text = "Показывать камеру в сцене",
        AutoSize = false,
    };

    private readonly NumericUpDown positionX = Number(3.0m, 0.25m);
    private readonly NumericUpDown positionY = Number(2.0m, 0.25m);
    private readonly NumericUpDown positionZ = Number(3.5m, 0.25m);

    private readonly NumericUpDown directionX = Number(-0.5m, 0.05m);
    private readonly NumericUpDown directionY = Number(-0.3m, 0.05m);
    private readonly NumericUpDown directionZ = Number(-0.8m, 0.05m);

    private readonly NumericUpDown fovInput = Number(55m, 1m);
    private readonly NumericUpDown nearInput = Number(0.1m, 0.05m);

    private readonly TextBox matrixPreview = new TextBox
    {
        ReadOnly = true,
        Multiline = true,
        WordWrap = false,
        ScrollBars = ScrollBars.Horizontal,
        Font = new Font("Consolas", 7.5f),
        BackColor = Color.FromArgb(250, 250, 250),
    };

    private readonly CheckBox rotateCheck = new CheckBox
    {
        Text = "Вращать камеру вокруг объекта",
        AutoSize = false,
    };

    private readonly NumericUpDown speedInput = Number(35m, 5m);
    private readonly Label angleLabel = new Label();
    private readonly Label readout = new Label();

    public CameraPanel(Scene scene)
    {
        this.scene = scene ?? throw new ArgumentNullException(nameof(scene));
        Name = nameof(CameraPanel);
        Size = new Size(270, 620);
        Margin = new Padding(3, 0, 3, 8);

        GroupBox group = Group("10. Камера", 0, 612);

        ConfigureCoordinateInput(positionX);
        ConfigureCoordinateInput(positionY);
        ConfigureCoordinateInput(positionZ);
        ConfigureDirectionInput(directionX);
        ConfigureDirectionInput(directionY);
        ConfigureDirectionInput(directionZ);

        fovInput.Minimum = 1;
        fovInput.Maximum = 179;
        fovInput.DecimalPlaces = 1;
        fovInput.Increment = 1m;

        nearInput.Minimum = 0.01m;
        nearInput.Maximum = 100m;
        nearInput.DecimalPlaces = 2;
        nearInput.Increment = 0.05m;

        speedInput.Minimum = -720;
        speedInput.Maximum = 720;
        speedInput.DecimalPlaces = 0;
        speedInput.Increment = 5m;

        enabledCheck.SetBounds(10, 20, 243, 22);
        group.Controls.Add(enabledCheck);

        AddLabel(group, "Положение камеры", 10, 48);
        AddLabels(group, 68);
        positionX.SetBounds(10, 86, 77, 25);
        positionY.SetBounds(92, 86, 77, 25);
        positionZ.SetBounds(174, 86, 77, 25);
        group.Controls.AddRange(new Control[] { positionX, positionY, positionZ });

        AddLabel(group, "Направление обзора", 10, 116);
        AddLabels(group, 136);
        directionX.SetBounds(10, 154, 77, 25);
        directionY.SetBounds(92, 154, 77, 25);
        directionZ.SetBounds(174, 154, 77, 25);
        group.Controls.AddRange(new Control[] { directionX, directionY, directionZ });

        AddLabel(group, "Поле зрения, °", 10, 186);
        fovInput.SetBounds(130, 183, 116, 25);
        group.Controls.Add(fovInput);

        AddLabel(group, "Ближняя плоскость", 10, 215);
        nearInput.SetBounds(130, 212, 116, 25);
        group.Controls.Add(nearInput);

        var applyButton = new Button
        {
            Text = "Применить камеру",
            Bounds = new Rectangle(10, 244, 160, 27),
        };
        applyButton.Click += (_, _) => ApplyCamera();
        group.Controls.Add(applyButton);

        var resetButton = new Button
        {
            Text = "Сброс",
            Bounds = new Rectangle(176, 244, 77, 27),
        };
        resetButton.Click += (_, _) => ResetCamera();
        group.Controls.Add(resetButton);

        AddLabel(group, "Матрица проекции P (аспект холста)", 10, 278);
        matrixPreview.SetBounds(10, 297, 243, 90);
        group.Controls.Add(matrixPreview);

        showCameraCheck.SetBounds(10, 392, 243, 22);
        group.Controls.Add(showCameraCheck);

        rotateCheck.SetBounds(10, 416, 243, 22);
        group.Controls.Add(rotateCheck);

        AddLabel(group, "Скорость вращения, °/с", 10, 444);
        speedInput.SetBounds(176, 441, 70, 25);
        group.Controls.Add(speedInput);

        angleLabel.AutoSize = false;
        angleLabel.SetBounds(10, 470, 243, 18);
        angleLabel.Font = new Font("Segoe UI", 8.2f);
        angleLabel.ForeColor = SystemColors.GrayText;
        group.Controls.Add(angleLabel);

        var resetOrbitButton = new Button
        {
            Text = "Вернуть камеру к объекту",
            Bounds = new Rectangle(10, 491, 243, 27),
        };
        resetOrbitButton.Click += (_, _) => ResetCamera();
        group.Controls.Add(resetOrbitButton);

        readout.AutoSize = false;
        readout.SetBounds(10, 523, 243, 48);
        readout.Font = new Font("Segoe UI", 8f);
        readout.ForeColor = SystemColors.GrayText;
        group.Controls.Add(readout);

        var hint = new Label
        {
            Text = "Камера задаётся положением, направлением обзора и матрицей " +
                   "перспективного проекционного преобразования.",
            Bounds = new Rectangle(10, 574, 243, 32),
            Font = new Font("Segoe UI", 8f),
            ForeColor = SystemColors.GrayText,
        };
        group.Controls.Add(hint);

        enabledCheck.CheckedChanged += (_, _) =>
        {
            if (syncing)
                return;
            scene.RenderMode = enabledCheck.Checked ? RenderMode.Camera : RenderMode.Wireframe;
        };

        showCameraCheck.CheckedChanged += (_, _) =>
        {
            if (!syncing)
                scene.ShowCameraGizmo = showCameraCheck.Checked;
        };

        timer.Tick += (_, _) => TimerTick();
        timer.Start();

        scene.Changed += SceneChanged;
        Disposed += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            scene.Changed -= SceneChanged;
        };

        lastModel = scene.Model;
        ResetCameraState();
        SyncFromScene();
    }

    private void SceneChanged(object sender, EventArgs e)
    {
        if (!ReferenceEquals(lastModel, scene.Model))
        {
            lastModel = scene.Model;
            ResetCameraState();
            lastModel = scene.Model;
        }

        SyncFromScene();
    }

    private void TimerTick()
    {
        if (rotateCheck.Checked && !syncing)
        {
            try
            {
                Camera camera = scene.SceneCamera;
                camera.RotateAround(camera.Target, (double)speedInput.Value * timer.Interval / 1000.0);
                scene.Refresh();
            }
            catch (ArgumentException)
            {
                rotateCheck.Checked = false;
            }
        }

        UpdateOrbitReadout();
        UpdateMatrixPreview();
    }

    private void ApplyCamera()
    {
        try
        {
            var position = new Point3D(
                (double)positionX.Value,
                (double)positionY.Value,
                (double)positionZ.Value);

            var direction = new Point3D(
                (double)directionX.Value,
                (double)directionY.Value,
                (double)directionZ.Value);

            if (direction.Length < 1e-9)
                throw new ArgumentException("Направление обзора не должно быть нулевым.");

            Camera camera = scene.SceneCamera;
            camera.SetPose(position, direction);
            camera.FieldOfViewDegrees = (double)fovInput.Value;
            camera.NearPlane = (double)nearInput.Value;

            scene.Refresh();
            SyncFromScene();
        }
        catch (Exception ex) when (ex is ArgumentException or OverflowException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось применить камеру",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ResetCamera()
    {
        ResetCameraState();
        scene.Refresh();
        SyncFromScene();
    }

    private void ResetCameraState()
    {
        Point3D center = scene.Model.Center();
        double radius = scene.Model.Vertices.Count == 0
            ? 1.0
            : scene.Model.Vertices.Max(vertex => (vertex - center).Length);

        scene.SceneCamera.OrbitAround(center, 35, 25, Math.Max(2.5, radius * 3.2));
        scene.SceneCamera.FieldOfViewDegrees = 55;
        scene.SceneCamera.NearPlane = 0.1;
    }

    private void SyncFromScene()
    {
        syncing = true;
        try
        {
            enabledCheck.Checked = scene.RenderMode == RenderMode.Camera;
            showCameraCheck.Checked = scene.ShowCameraGizmo;

            if (!AnyInputFocused())
            {
                Camera camera = scene.SceneCamera;
                Point3D position = camera.Position;
                Point3D direction = camera.Direction;

                positionX.Value = Clamp(position.X);
                positionY.Value = Clamp(position.Y);
                positionZ.Value = Clamp(position.Z);

                directionX.Value = Clamp(direction.X, -1, 1);
                directionY.Value = Clamp(direction.Y, -1, 1);
                directionZ.Value = Clamp(direction.Z, -1, 1);

                fovInput.Value = Clamp(camera.FieldOfViewDegrees, (double)fovInput.Minimum, (double)fovInput.Maximum);
                nearInput.Value = Clamp(camera.NearPlane, (double)nearInput.Minimum, (double)nearInput.Maximum);
            }

            UpdateMatrixPreview();
            UpdateOrbitReadout();
        }
        finally
        {
            syncing = false;
        }
    }

    private void UpdateMatrixPreview()
    {
        double aspect = scene.CameraAspectRatio > 1e-6
            ? scene.CameraAspectRatio
            : CameraRenderer.LastAspectRatio;
        string text = scene.SceneCamera.GetProjectionMatrix(aspect).ToString();
        if (matrixPreview.Text != text)
            matrixPreview.Text = text;
    }

    private void UpdateOrbitReadout()
    {
        Camera camera = scene.SceneCamera;
        var (azimuth, elevation) = camera.GetOrbitAngles(camera.Target);
        azimuth = (azimuth % 360.0 + 360.0) % 360.0;

        string angle = $"Азимут: {azimuth:0.#}°; высота: {elevation:0.#}°";
        if (angleLabel.Text != angle)
            angleLabel.Text = angle;

        string details = $"Позиция: {camera.Position}{Environment.NewLine}" +
                         $"Направление: {camera.Direction}{Environment.NewLine}" +
                         $"Расстояние до объекта: {camera.Distance:0.##}";
        if (readout.Text != details)
            readout.Text = details;
    }

    private bool AnyInputFocused() =>
        positionX.Focused || positionY.Focused || positionZ.Focused ||
        directionX.Focused || directionY.Focused || directionZ.Focused ||
        fovInput.Focused || nearInput.Focused;

    private static decimal Clamp(double value, double minimum = -10000, double maximum = 10000) =>
        (decimal)Math.Clamp(value, minimum, maximum);

    private static void ConfigureCoordinateInput(NumericUpDown input)
    {
        input.Minimum = -1000;
        input.Maximum = 1000;
        input.DecimalPlaces = 2;
        input.Increment = 0.25m;
    }

    private static void ConfigureDirectionInput(NumericUpDown input)
    {
        input.Minimum = -1;
        input.Maximum = 1;
        input.DecimalPlaces = 3;
        input.Increment = 0.05m;
    }

    private GroupBox Group(string caption, int top, int height)
    {
        var group = new GroupBox { Text = caption, Bounds = new Rectangle(0, top, 263, height) };
        Controls.Add(group);
        return group;
    }

    private static NumericUpDown Number(decimal value, decimal increment) => new()
    {
        DecimalPlaces = increment < 1m ? 2 : 0,
        Minimum = -10000,
        Maximum = 10000,
        Increment = increment,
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
