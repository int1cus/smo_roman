using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows;

namespace Экзамен_МатМод_СМО
{
    /// <summary>
    /// Логика взаимодействия для MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private struct CalculationResult
        {
            public double Rho { get; set; }      // Коэффициент загрузки системы (ρ).
            public double L { get; set; }        // Среднее число заявок в системе.
            public double Lq { get; set; }       // Среднее число заявок в очереди.
            public double W { get; set; }        // Среднее время пребывания заявки в системе.
            public double Wq { get; set; }       // Среднее время ожидания в очереди.
            public double Refusal { get; set; }  // Вероятность отказа (Pотк).
        }

        private CalculationResult? _lastResult;

        public MainWindow()
        {
            InitializeComponent();
            SetDefaults();
        }

        private void SetDefaults()
        {
            LambdaTextBox.Text = "10";
            MuTextBox.Text = "6";
            ChannelsTextBox.Text = "2";
            QueueSizeTextBox.Text = "5";
            ResultsTextBox.Text = string.Empty;
            _lastResult = null;
        }

        private void CalculateButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                if (!TryGetInputs(out double lambda, out double mu, out int n, out int m))
                {
                    return;
                }

                string systemType = GetSelectedSystemType();
                CalculationResult result;

                if (systemType.StartsWith("M/M/1", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateMM1(lambda, mu);
                }
                else if (systemType.StartsWith("M/M/n", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateMMN(lambda, mu, n);
                }
                else if (systemType.StartsWith("С отказами (1 канал)", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateRefusalSingle(lambda, mu);
                }
                else if (systemType.StartsWith("С отказами (n каналов)", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateRefusalMulti(lambda, mu, n);
                }
                else if (systemType.StartsWith("Ограниченная очередь (1 канал)", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateLimitedQueueSingle(lambda, mu, m);
                }
                else if (systemType.StartsWith("Ограниченная очередь (n каналов)", StringComparison.OrdinalIgnoreCase))
                {
                    result = CalculateLimitedQueue(lambda, mu, n, m);
                }
                else
                {
                    MessageBox.Show("Выберите корректный тип системы.", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
                    return;
                }

                _lastResult = result;
                ResultsTextBox.Text = FormatResult(result);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка при расчете: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void ClearButton_Click(object sender, RoutedEventArgs e)
        {
            LambdaTextBox.Clear();
            MuTextBox.Clear();
            ChannelsTextBox.Clear();
            QueueSizeTextBox.Clear();
            ResultsTextBox.Clear();
            _lastResult = null;
            SystemTypeComboBox.SelectedIndex = 0;
        }

        private void LoadFromFileButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new OpenFileDialog
                {
                    Title = "Выберите TXT-файл с входными данными",
                    Filter = "Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*"
                };

                bool? dialogResult = dialog.ShowDialog();
                if (dialogResult != true)
                {
                    return;
                }

                Dictionary<string, string> values = ReadInputFile(dialog.FileName);

                if (values.ContainsKey("type"))
                {
                    SelectSystemType(values["type"]);
                }

                LambdaTextBox.Text = values.ContainsKey("λ") ? values["λ"] : string.Empty;
                MuTextBox.Text = values.ContainsKey("μ") ? values["μ"] : string.Empty;
                ChannelsTextBox.Text = values.ContainsKey("n") ? values["n"] : string.Empty;
                QueueSizeTextBox.Text = values.ContainsKey("m") ? values["m"] : string.Empty;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка чтения файла: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void SaveToFileButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                var dialog = new SaveFileDialog
                {
                    Title = "Сохранить результат в TXT",
                    Filter = "Текстовые файлы (*.txt)|*.txt|Все файлы (*.*)|*.*",
                    FileName = "smo_result.txt"
                };

                bool? dialogResult = dialog.ShowDialog();
                if (dialogResult != true)
                {
                    return;
                }

                string content = BuildSaveContent();
                File.WriteAllText(dialog.FileName, content);
                MessageBox.Show("Результат успешно сохранен.", "Готово", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Ошибка сохранения файла: {ex.Message}", "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private bool TryGetInputs(out double lambda, out double mu, out int n, out int m)
        {
            lambda = 0;
            mu = 0;
            n = 0;
            m = 0;

            if (string.IsNullOrWhiteSpace(LambdaTextBox.Text) ||
                string.IsNullOrWhiteSpace(MuTextBox.Text) ||
                string.IsNullOrWhiteSpace(ChannelsTextBox.Text) ||
                string.IsNullOrWhiteSpace(QueueSizeTextBox.Text))
            {
                MessageBox.Show("Заполните все поля входных данных.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            try
            {
                lambda = ParseDouble(LambdaTextBox.Text);
                mu = ParseDouble(MuTextBox.Text);

                if (!int.TryParse(ChannelsTextBox.Text.Trim(), out n))
                {
                    MessageBox.Show("Поле n должно быть целым числом.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }

                if (!int.TryParse(QueueSizeTextBox.Text.Trim(), out m))
                {
                    MessageBox.Show("Поле m должно быть целым числом.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                    return false;
                }
            }
            catch (Exception)
            {
                MessageBox.Show("Проверьте формат чисел λ и μ (используйте числа).", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (lambda <= 0 || mu <= 0)
            {
                MessageBox.Show("Параметры λ и μ должны быть больше 0.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (n < 1)
            {
                MessageBox.Show("Параметр n должен быть не меньше 1.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            string selectedType = GetSelectedSystemType();
            if (IsSingleChannelSystemType(selectedType) && n != 1)
            {
                MessageBox.Show("Для одноканального типа СМО значение n должно быть равно 1.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            if (m < 0)
            {
                MessageBox.Show("Параметр m должен быть не меньше 0.", "Валидация", MessageBoxButton.OK, MessageBoxImage.Warning);
                return false;
            }

            return true;
        }

        private string GetSelectedSystemType()
        {
            return (SystemTypeComboBox.SelectedItem as System.Windows.Controls.ComboBoxItem)?.Content?.ToString() ?? string.Empty;
        }

        private bool IsSingleChannelSystemType(string systemType)
        {
            return systemType.StartsWith("M/M/1", StringComparison.OrdinalIgnoreCase) ||
                   systemType.StartsWith("С отказами (1 канал)", StringComparison.OrdinalIgnoreCase) ||
                   systemType.StartsWith("Ограниченная очередь (1 канал)", StringComparison.OrdinalIgnoreCase);
        }

        private double ParseDouble(string raw)
        {
            string normalized = raw.Trim().Replace(',', '.');
            return double.Parse(normalized, CultureInfo.InvariantCulture);
        }

        // M/M/1:
        // ρ = λ / μ
        // L = ρ / (1 - ρ)
        // Lq = ρ² / (1 - ρ)
        // W = 1 / (μ - λ)
        // Wq = λ / (μ(μ - λ))
        private CalculationResult CalculateMM1(double lambda, double mu)
        {
            if (lambda >= mu)
            {
                throw new InvalidOperationException("Для M/M/1 необходимо λ < μ (иначе система неустойчива).");
            }

            double rho = lambda / mu;
            double l = rho / (1.0 - rho);
            double lq = (rho * rho) / (1.0 - rho);
            double w = 1.0 / (mu - lambda);
            double wq = lambda / (mu * (mu - lambda));

            return new CalculationResult
            {
                Rho = rho,
                L = l,
                Lq = lq,
                W = w,
                Wq = wq,
                Refusal = 0
            };
        }

        // M/M/n (с ожиданием, формула Эрланга C):
        // a = λ / μ - приведенная нагрузка.
        // ρ = λ / (nμ) - загрузка системы.
        // p0 = [sum(k=0..n-1, a^k/k!) + a^n/(n!(1-ρ))]^-1
        // Lq = p0 * a^n * ρ / (n!(1-ρ)^2)
        // L = Lq + a, W = L/λ, Wq = Lq/λ
        private CalculationResult CalculateMMN(double lambda, double mu, int n)
        {
            double a = lambda / mu;
            double rho = lambda / (n * mu);

            if (rho >= 1.0)
            {
                throw new InvalidOperationException("Для M/M/n необходимо ρ < 1 (иначе система неустойчива).");
            }

            double sum = 0;
            for (int k = 0; k <= n - 1; k++)
            {
                sum += Math.Pow(a, k) / Factorial(k);
            }

            double tail = Math.Pow(a, n) / (Factorial(n) * (1.0 - rho));
            double p0 = 1.0 / (sum + tail);

            double lq = p0 * Math.Pow(a, n) * rho / (Factorial(n) * Math.Pow(1.0 - rho, 2));
            double l = lq + a;
            double w = l / lambda;
            double wq = lq / lambda;

            return new CalculationResult
            {
                Rho = rho,
                L = l,
                Lq = lq,
                W = w,
                Wq = wq,
                Refusal = 0
            };
        }

        // С отказами (1 канал), система M/M/1/1 (Эрланг B для n=1):
        // a = λ/μ - предложенная нагрузка.
        // Pотк = a / (1 + a)
        // L = a / (1 + a) - среднее число в системе (занят канал или нет).
        private CalculationResult CalculateRefusalSingle(double lambda, double mu)
        {
            double a = lambda / mu;
            double refusal = a / (1.0 + a);
            double lambdaEff = lambda * (1.0 - refusal);
            double l = a / (1.0 + a);
            double w = lambdaEff > 0 ? l / lambdaEff : 0;

            return new CalculationResult
            {
                Rho = lambda / mu,
                L = l,
                Lq = 0,
                W = w,
                Wq = 0,
                Refusal = refusal
            };
        }

        // С отказами (n каналов), система M/M/n/n:
        // Формула Эрланга B:
        // Pотк = (a^n / n!) / sum(k=0..n, a^k / k!)
        // a = λ/μ
        private CalculationResult CalculateRefusalMulti(double lambda, double mu, int n)
        {
            double a = lambda / mu;
            double numerator = Math.Pow(a, n) / Factorial(n);

            double denominator = 0;
            for (int k = 0; k <= n; k++)
            {
                denominator += Math.Pow(a, k) / Factorial(k);
            }

            double refusal = numerator / denominator;
            double lambdaEff = lambda * (1.0 - refusal);
            double l = a * (1.0 - refusal); // carried traffic: среднее число занятых каналов.
            double w = lambdaEff > 0 ? l / lambdaEff : 0;

            return new CalculationResult
            {
                Rho = lambda / (n * mu),
                L = l,
                Lq = 0,
                W = w,
                Wq = 0,
                Refusal = refusal
            };
        }

        // Ограниченная очередь M/M/n/m:
        // m - размер очереди, n - число каналов, K = n + m - максимальное число заявок в системе.
        // P0 = 1 / [sum(k=0..n-1, a^k/k!) + (a^n/n!) * sum(j=0..m, (a/n)^j)]
        // Pотк = PK (вероятность заполнения всей системы до K).
        private CalculationResult CalculateLimitedQueue(double lambda, double mu, int n, int m)
        {
            double a = lambda / mu;
            int kMax = n + m;

            double firstPart = 0;
            for (int k = 0; k <= n - 1; k++)
            {
                firstPart += Math.Pow(a, k) / Factorial(k);
            }

            double secondSum = 0;
            for (int j = 0; j <= m; j++)
            {
                secondSum += Math.Pow(a / n, j);
            }

            double p0 = 1.0 / (firstPart + (Math.Pow(a, n) / Factorial(n)) * secondSum);

            var probabilities = new double[kMax + 1];
            for (int k = 0; k <= kMax; k++)
            {
                if (k < n)
                {
                    probabilities[k] = p0 * Math.Pow(a, k) / Factorial(k);
                }
                else
                {
                    probabilities[k] = p0 * (Math.Pow(a, n) / Factorial(n)) * Math.Pow(a / n, k - n);
                }
            }

            double refusal = probabilities[kMax];
            double lambdaEff = lambda * (1.0 - refusal);

            double l = 0;
            for (int k = 0; k <= kMax; k++)
            {
                l += k * probabilities[k];
            }

            double lq = 0;
            for (int k = n; k <= kMax; k++)
            {
                lq += (k - n) * probabilities[k];
            }

            double w = lambdaEff > 0 ? l / lambdaEff : 0;
            double wq = lambdaEff > 0 ? lq / lambdaEff : 0;
            double rho = lambdaEff / (n * mu);

            return new CalculationResult
            {
                Rho = rho,
                L = l,
                Lq = lq,
                W = w,
                Wq = wq,
                Refusal = refusal
            };
        }

        // Отдельный режим для одноканальной ограниченной очереди.
        private CalculationResult CalculateLimitedQueueSingle(double lambda, double mu, int m)
        {
            return CalculateLimitedQueue(lambda, mu, 1, m);
        }

        private double Factorial(int n)
        {
            if (n < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(n), "Факториал определен только для n >= 0.");
            }

            double result = 1;
            for (int i = 2; i <= n; i++)
            {
                result *= i;
            }

            return result;
        }

        private string FormatResult(CalculationResult result)
        {
            return
                $"ρ (коэффициент загрузки) = {result.Rho:F4}{Environment.NewLine}" +
                $"L (среднее число заявок в системе) = {result.L:F4}{Environment.NewLine}" +
                $"Lq (среднее число в очереди) = {result.Lq:F4}{Environment.NewLine}" +
                $"W (среднее время в системе) = {result.W:F4}{Environment.NewLine}" +
                $"Wq (среднее время ожидания) = {result.Wq:F4}{Environment.NewLine}" +
                $"Pотк (вероятность отказа) = {result.Refusal:F4}";
        }

        private Dictionary<string, string> ReadInputFile(string filePath)
        {
            var values = new Dictionary<string, string>();
            bool hasNamedSections = false;
            bool isInputSection = true;

            foreach (string rawLine in File.ReadAllLines(filePath))
            {
                string line = rawLine.Trim();
                if (string.IsNullOrWhiteSpace(line))
                {
                    continue;
                }

                if (line.Equals("Входные данные:", StringComparison.OrdinalIgnoreCase))
                {
                    hasNamedSections = true;
                    isInputSection = true;
                    continue;
                }

                if (line.Equals("Результаты:", StringComparison.OrdinalIgnoreCase))
                {
                    hasNamedSections = true;
                    isInputSection = false;
                    continue;
                }

                if (hasNamedSections && !isInputSection)
                {
                    continue;
                }

                string[] parts = line.Split(new[] { '=' }, 2);
                if (parts.Length != 2)
                {
                    continue;
                }

                string key = NormalizeInputKey(parts[0]);
                string value = parts[1].Trim();
                values[key] = value;
            }

            return values;
        }

        private string NormalizeInputKey(string source)
        {
            string key = source.Trim().ToLowerInvariant();

            if (key == "тип системы" || key == "тип" || key == "type" || key == "system")
            {
                return "type";
            }

            if (key == "lambda" || key == "λ")
            {
                return "λ";
            }

            if (key == "mu" || key == "mju" || key == "μ")
            {
                return "μ";
            }

            if (key == "n")
            {
                return "n";
            }

            if (key == "m")
            {
                return "m";
            }

            return key;
        }

        private void SelectSystemType(string typeName)
        {
            if (string.IsNullOrWhiteSpace(typeName))
            {
                return;
            }

            string normalized = MapLegacyTypeName(typeName.Trim());
            for (int i = 0; i < SystemTypeComboBox.Items.Count; i++)
            {
                if (!(SystemTypeComboBox.Items[i] is System.Windows.Controls.ComboBoxItem item))
                {
                    continue;
                }

                string content = item.Content?.ToString() ?? string.Empty;
                if (string.Equals(content, normalized, StringComparison.OrdinalIgnoreCase))
                {
                    SystemTypeComboBox.SelectedIndex = i;
                    return;
                }
            }
        }

        private string MapLegacyTypeName(string typeName)
        {
            switch (typeName)
            {
                case "M/M/1":
                    return "M/M/1 — одноканальная СМО с ожиданием (без ограничения очереди)";
                case "M/M/n":
                    return "M/M/n — многоканальная СМО с ожиданием (без ограничения очереди)";
                case "С отказами (1 канал)":
                    return "С отказами (1 канал) — одноканальная система без очереди";
                case "С отказами (n каналов)":
                    return "С отказами (n каналов) — многоканальная система без очереди";
                case "Ограниченная очередь":
                case "Ограниченная очередь (n каналов)":
                    return "Ограниченная очередь (n каналов) — M/M/n/m, очередь ограничена m";
                case "Ограниченная очередь (1 канал)":
                case "M/M/1/m":
                    return "Ограниченная очередь (1 канал) — M/M/1/m, очередь ограничена m";
                default:
                    return typeName;
            }
        }

        private string BuildSaveContent()
        {
            string resultBlock;
            if (_lastResult.HasValue)
            {
                CalculationResult result = _lastResult.Value;
                resultBlock =
                    $"ρ={result.Rho:F4}{Environment.NewLine}" +
                    $"L={result.L:F4}{Environment.NewLine}" +
                    $"Lq={result.Lq:F4}{Environment.NewLine}" +
                    $"W={result.W:F4}{Environment.NewLine}" +
                    $"Wq={result.Wq:F4}{Environment.NewLine}" +
                    $"Pотк={result.Refusal:F4}";
            }
            else
            {
                resultBlock = "Расчет еще не выполнен.";
            }

            return
                "Входные данные:" + Environment.NewLine +
                $"Тип системы={GetSelectedSystemType()}{Environment.NewLine}" +
                $"λ={LambdaTextBox.Text.Trim()}{Environment.NewLine}" +
                $"μ={MuTextBox.Text.Trim()}{Environment.NewLine}" +
                $"n={ChannelsTextBox.Text.Trim()}{Environment.NewLine}" +
                $"m={QueueSizeTextBox.Text.Trim()}{Environment.NewLine}" +
                Environment.NewLine +
                "Результаты:" + Environment.NewLine +
                resultBlock;
        }
    }
}
