# Разбор кода: Лабораторная №7, часть Человека 1 — OBJ-ввод/вывод

Что добавлено поверх готовой Lab6:

1. **`Lab6/IO/ObjLoader.cs`** — загрузка модели из Wavefront OBJ.
2. **`Lab6/IO/ObjSaver.cs`** — сохранение модели в Wavefront OBJ.
3. **`Lab6/MainForm.cs` + `MainForm.Designer.cs`** — кнопки «Открыть OBJ…» / «Сохранить OBJ…».
4. **`Lab6.Tests/`** — консольный прогон: 16 проверок без внешних зависимостей.
5. **`samples/`** — готовые OBJ-файлы всех пяти правильных многогранников в корне репозитория.

Классы `Geometry/*` (точка, грань, многогранник, матрица) **не менялись** — вся новая работа опирается на них.

---

## Оглавление

- [Главное соглашение](#главное-соглашение)
- [Обзор потока данных](#обзор-потока-данных)
- [ObjLoader — загрузка Wavefront OBJ](#objloader--загрузка-wavefront-obj)
- [ObjSaver — сохранение в Wavefront OBJ](#objsaver--сохранение-в-wavefront-obj)
- [MainForm — обработчики кнопок](#mainform--обработчики-кнопок)
- [MainForm.Designer.cs — новые элементы формы](#mainformdesignercs--новые-элементы-формы)
- [Lab6.Tests — консольный прогон](#lab6tests--консольный-прогон)
- [Lab6.Tests.csproj — проект тестов](#lab6testscsproj--проект-тестов)
- [samples/ — готовые модели](#samples--готовые-модели)
- [.gitignore](#gitignore)
- [Как всё связано: нажатие «Открыть OBJ…»](#как-всё-связано-нажатие-открыть-obj)

Легенда: в схемах `→` — вызов или передача данных; fenced-блоки `csharp`/`obj`/`xml` — точный код с диска; маркированные списки под блоком — пояснения к нему.

---

## Главное соглашение

```
Любая модель = Polyhedron (вершины + грани) → Scene.SetModel → отрисовка и преобразования Lab6
```

- OBJ-файл, фигура вращения и график f(x,y) в итоге дают **один и тот же класс `Polyhedron`**. Поэтому преобразования и проекции из Lab6 работают с ними без единой строчки нового кода.
- В файле OBJ индексы вершин начинаются **с 1**, в классах Lab6 — **с 0**. Вся арифметика «±1» в коде — только про это.
- Числа в OBJ читаются и пишутся в **инвариантной культуре**: дробная часть через точку, независимо от русской локали Windows.

---

## Обзор потока данных

```
Открыть OBJ…                          Сохранить OBJ…
     │                                     │
OpenFileDialog                        SaveFileDialog
     │ путь                                │ путь
     ▼                                     ▼
ObjLoader.Load(path)                  ObjSaver.Save(model, path)
     │ File.ReadAllText                    │ ObjSaver.Write(model)
     ▼                                     ▼
ObjLoader.Parse(text, name)           текст: # имя / o имя / v… / f…
     │ построчно: v → вершины              │ File.WriteAllText (UTF-8)
     │          f → грани                  ▼
     ▼                                 файл на диске
new Polyhedron(...)
     │
     ▼
Scene.SetModel(model) ──→ событие Changed ──→ перерисовка canvas
     │
     ▼
панели преобразований Lab6 работают как с обычной фигурой
```

---

## ObjLoader — загрузка Wavefront OBJ

Файл: `Lab6/IO/ObjLoader.cs`

Класс статический: состояние не хранит, два публичных метода — `Load` (из файла) и `Parse` (из строки, удобно для тестов).

### `Load` — вход из файла

```csharp
    public static Polyhedron Load(string path)
    {
        string text = File.ReadAllText(path);
        return Parse(text, Path.GetFileNameWithoutExtension(path));
    }
```

- Читает файл целиком и делегирует разбор `Parse`.
- Имя модели по умолчанию — имя файла без расширения (`cube.obj` → `cube`). Если внутри файла есть строка `o Имя`, она приоритетнее (см. `Parse`).
- Ошибки чтения (файл занят, нет доступа) пробрасываются наверх как `IOException` — их ловит форма.

### `Parse` — построчный разбор

```csharp
    public static Polyhedron Parse(string text, string name)
    {
        var vertices = new List<Point3D>();
        var faces = new List<Face>();
        string objectName = null;

        string[] lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            string line = lines[i].Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            string[] parts = line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            int lineNo = i + 1;
            switch (parts[0])
            {
                case "v":
                    vertices.Add(ParseVertex(parts, lineNo));
                    break;
                case "f":
                    faces.Add(ParseFace(parts, vertices.Count, lineNo));
                    break;
                case "o":
                    if (objectName == null && parts.Length > 1)
                        objectName = string.Join(' ', parts.Skip(1));
                    break;
            }
        }

        if (vertices.Count == 0)
            throw new FormatException("В файле нет ни одной вершины (v)");
        if (faces.Count == 0)
            throw new FormatException("В файле нет ни одной грани (f)");

        return new Polyhedron(objectName ?? name, vertices, faces);
    }
```

- `Trim()` убирает `\r` от_windows-переносов `\r\n` и пробелы по краям.
- Пустые строки и комментарии `#` пропускаются.
- `Split((char[])null, RemoveEmptyEntries)` режет по любым пробельным символам подряд — табы и двойные пробелы не ломают разбор.
- `lineNo = i + 1` — номер строки **для человека** (с 1): он попадает в текст ошибки, чтобы файл можно было починить.
- understood-команды только три: `v` (вершина), `f` (грань), `o` (имя объекта). Остальное (`vt`, `vn`, `usemtl`, `s`, `g`…) молча игнорируется — для отображения граней они не нужны.
- `o` запоминается **один раз** (`objectName == null`): первое имя объекта в файле.
- В конце — две проверки целостности: без вершин или без граней модель бессмысленна, бросаем `FormatException`.
- `objectName ?? name` — имя из `o`, иначе имя файла.
- Сам конструктор `Polyhedron` дополнительно проверяет, что каждая грань ссылается на существующую вершину, — второй рубеж обороны.

### `ParseVertex` — одна вершина

```csharp
    private static Point3D ParseVertex(string[] parts, int lineNo)
    {
        if (parts.Length < 4)
            throw new FormatException($"Строка {lineNo}: у вершины v должно быть 3 координаты");

        double[] xyz = new double[3];
        for (int k = 0; k < 3; k++)
        {
            if (!double.TryParse(parts[k + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out xyz[k])
                || !double.IsFinite(xyz[k]))
                throw new FormatException($"Строка {lineNo}: некорректная координата вершины \"{parts[k + 1]}\"");
        }
        return new Point3D(xyz[0], xyz[1], xyz[2]);
    }
```

- `parts.Length < 4` — нужно `v` + три числа. Четвёртая координата `w` в OBJ допустима, но мы её не используем: лишние токены просто игнорируются.
- `NumberStyles.Float` + `InvariantCulture` — понимает и `0.5`, и `1e-3`, и `-2`; запятая как разделитель дроби **не** принимается (это стандарт формата).
- `TryParse` вместо `Parse` — чтобы вместо голого `FormatException` от рантайма выдать своё сообщение с номером строки и проблемным токеном.
- `IsFinite` отсекает `NaN` и бесконечности (например, токен `1e999`): такая вершина сломала бы отрисовку.

### `ParseFace` — одна грань

```csharp
    private static Face ParseFace(string[] parts, int vertexCount, int lineNo)
    {
        if (parts.Length < 4)
            throw new FormatException($"Строка {lineNo}: у грани f должно быть хотя бы 3 вершины");

        var indices = new List<int>();
        for (int k = 1; k < parts.Length; k++)
        {
            // токен грани может быть v, v/vt, v/vt/vn или v//vn — индекс вершины всегда первый
            string token = parts[k].Split('/')[0];
            if (!int.TryParse(token, NumberStyles.Integer, CultureInfo.InvariantCulture, out int idx) || idx == 0)
                throw new FormatException($"Строка {lineNo}: некорректный индекс вершины \"{parts[k]}\"");

            int zeroBased = idx > 0 ? idx - 1 : vertexCount + idx;
            if (zeroBased < 0 || zeroBased >= vertexCount)
                throw new FormatException($"Строка {lineNo}: грань ссылается на несуществующую вершину {idx}");
            indices.Add(zeroBased);
        }
        return new Face(indices);
    }
```

- Грань — минимум треугольник (`f` + 3 токена). Многоугольные грани (как у додекаэдра) поддерживаются: цикл идёт по **всем** токенам.
- `Split('/')[0]` — из токена `3/1/2` берём `3`: индекс вершины всегда стоит первым, texture/normal индексы нам не нужны.
- `idx == 0` запрещён: в OBJ нумерация с 1, нуля не бывает.
- **Отрицательные индексы** — относительные: `-1` значит «последняя из уже прочитанных вершин». Перевод: `vertexCount + idx`. Поэтому `ParseFace` получает `vertices.Count` — число вершин, прочитанных **к моменту этой грани**.
- Проверка диапазона `0..vertexCount-1` — до создания `Face`, с понятным сообщением и номером строки.

---

## ObjSaver — сохранение в Wavefront OBJ

Файл: `Lab6/IO/ObjSaver.cs`

### `Save` — запись на диск

```csharp
    public static void Save(Polyhedron polyhedron, string path) =>
        File.WriteAllText(path, Write(polyhedron), new UTF8Encoding(false));
```

- Текст готовит `Write`, здесь только запись файла.
- `new UTF8Encoding(false)` — UTF-8 **без BOM**. Имя модели в комментариях русское; BOM некоторым парсерам OBJ мешает, а UTF-8 его не требует.
- Ошибки записи (`IOException`) пробрасываются в форму — она покажет MessageBox.

### `Write` — модель в текст OBJ

```csharp
    public static string Write(Polyhedron polyhedron)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# " + polyhedron.Name);
        sb.AppendLine("o " + polyhedron.Name);

        foreach (Point3D v in polyhedron.Vertices)
            sb.AppendLine(string.Format(CultureInfo.InvariantCulture, "v {0:R} {1:R} {2:R}", v.X, v.Y, v.Z));

        foreach (Face face in polyhedron.Faces)
            sb.AppendLine("f " + string.Join(" ", face.Indices.Select(i => (i + 1).ToString(CultureInfo.InvariantCulture))));

        return sb.ToString();
    }
```

- `# имя` — комментарий для человека, `o имя` — имя объекта, которое `ObjLoader` прочитает обратно. Поэтому round-trip сохраняет даже имя модели.
- Формат **`R`** («round-trip») — кратчайшая строка, из которой `double` восстанавливается **бит-в-бит**. Никакого округления: именно поэтому тесты сравнивают координаты строгим `==`, а не с допуском.
- `InvariantCulture` — точка как разделитель дроби на любой локали.
- `i + 1` — перевод индексов из 0-базы Lab6 в 1-базу OBJ.
- Порядок строк канонический: сначала все `v`, потом все `f`. Грани ссылаются на уже объявленные вершины — файл валиден для любого стороннего просмотрщика.
- Публичный `Write` нужен тестам: round-trip «через строку» идёт без файловой системы.

---

## MainForm — обработчики кнопок

Файл: `Lab6/MainForm.cs`

Добавлен `using Lab6.IO;` и два обработчика. Вся остальная логика формы не тронута.

### `openButton_Click` — «Открыть OBJ…»

```csharp
    private void openButton_Click(object sender, EventArgs e)
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Открыть модель",
            Filter = "Wavefront OBJ (*.obj)|*.obj|Все файлы (*.*)|*.*",
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
            return;

        try
        {
            scene.SetModel(ObjLoader.Load(dialog.FileName));
            polyhedronCombo.SelectedIndex = -1;
        }
        catch (Exception ex) when (ex is FormatException or IOException or ArgumentException)
        {
            MessageBox.Show(this, ex.Message, "Не удалось открыть OBJ",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
```

- `using var dialog` — диалог освобождается при выходе из метода.
- Отмена диалога (`!= OK`) — просто выход, сцена не трогается.
- `ObjLoader.Load` → `scene.SetModel` — та же точка входа, что у выпадающего списка многогранников. Дальше событие `Changed` перерисовывает canvas и обновляет счётчик вершин/рёбер/граней.
- `polyhedronCombo.SelectedIndex = -1` — сбрасываем выбор «Тетраэдр/Куб/…», чтобы список не врал, что на экране фигура из фабрики. Обработчик списка при индексе `-1` выходит сразу (`if (SelectedIndex < 0) return;`), рекурсии нет.
- Фильтр `when (ex is FormatException or IOException or ArgumentException)` — ловим **ожидаемые** ошибки: битый формат, занятый файл, некорректная геометрия. Неожиданные исключения не глотаем.
- Текст ошибки от `ObjLoader` уже содержит номер строки файла — он и попадает в MessageBox.

### `saveButton_Click` — «Сохранить OBJ…»

```csharp
    private void saveButton_Click(object sender, EventArgs e)
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Сохранить модель",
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
```

- Сохраняется **текущее** состояние `scene.Model` — со всеми применёнными преобразованиями, а не исходная фигура.
- `FileName` по умолчанию — имя модели + `.obj` (например, `Додекаэдр.obj`).
- `SaveFileDialog` сам спрашивает подтверждение перезаписи существующего файла.
- Ошибка записи (диск полон, файл занят) — MessageBox, приложение продолжает работать.

---

## MainForm.Designer.cs — новые элементы формы

Файл: `Lab6/MainForm.Designer.cs`

Добавлена группа `fileGroup` с двумя кнопками в левую панель `controlsPanel` — сразу под группой «Многогранник».

### Создание элементов

```csharp
            this.fileGroup = new System.Windows.Forms.GroupBox();
            this.openButton = new System.Windows.Forms.Button();
            this.saveButton = new System.Windows.Forms.Button();
```

```csharp
            this.controlsPanel.Controls.Add(this.polyhedronGroup);
            this.controlsPanel.Controls.Add(this.fileGroup);
```

- `controlsPanel` — `FlowLayoutPanel` с `TopDown`: порядок добавления = порядок сверху вниз. Группа файла встаёт второй.
- `fileGroup.SuspendLayout()` / `ResumeLayout(false)` добавлены рядом с остальными — стандартная схема дизайнера, чтобы не было мерцания при раскладке.

### Группа «Файл (Wavefront OBJ)»

```csharp
            //
            // fileGroup
            //
            this.fileGroup.Controls.Add(this.openButton);
            this.fileGroup.Controls.Add(this.saveButton);
            this.fileGroup.Location = new System.Drawing.Point(9, 187);
            this.fileGroup.Name = "fileGroup";
            this.fileGroup.Size = new System.Drawing.Size(270, 62);
            this.fileGroup.TabIndex = 1;
            this.fileGroup.TabStop = false;
            this.fileGroup.Text = "Файл (Wavefront OBJ)";
```

- Ширина 270 — как у группы «Многогранник», левая панель выглядит единообразно.
- `TabStop = false` — по Tab фокус идёт сразу на кнопки, а не на рамку группы.

### Кнопки

```csharp
            //
            // openButton
            //
            this.openButton.Location = new System.Drawing.Point(10, 24);
            this.openButton.Name = "openButton";
            this.openButton.Size = new System.Drawing.Size(120, 27);
            this.openButton.TabIndex = 0;
            this.openButton.Text = "Открыть OBJ…";
            this.openButton.UseVisualStyleBackColor = true;
            this.openButton.Click += new System.EventHandler(this.openButton_Click);
```

```csharp
            //
            // saveButton
            //
            this.saveButton.Location = new System.Drawing.Point(140, 24);
            this.saveButton.Name = "saveButton";
            this.saveButton.Size = new System.Drawing.Size(120, 27);
            this.saveButton.TabIndex = 1;
            this.saveButton.Text = "Сохранить OBJ…";
            this.saveButton.UseVisualStyleBackColor = true;
            this.saveButton.Click += new System.EventHandler(this.saveButton_Click);
```

- Две кнопки 120px в ряд: x=10 и x=140, зазор 10px.
- Многоточие в тексте — стандартный признак «кнопка откроет диалог».
- `Click += ...` — единственная связка дизайнера с кодом формы: сами обработчики живут в `MainForm.cs`.

### Поля класса

```csharp
        private System.Windows.Forms.GroupBox fileGroup;
        private System.Windows.Forms.Button openButton;
        private System.Windows.Forms.Button saveButton;
```

---
