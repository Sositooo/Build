using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace Build.Pages
{
    public partial class RentalReportPage : Page
    {
        private List<RentalReportRow> rows = new List<RentalReportRow>();
        private static readonly CultureInfo Russian = CultureInfo.GetCultureInfo("ru-RU");

        public RentalReportPage()
        {
            InitializeComponent();
            StartPicker.SelectedDate = DateTime.Today.AddMonths(-3);
            EndPicker.SelectedDate = DateTime.Today;
            Loaded += Generate_Click;
        }

        private void Generate_Click(object sender, RoutedEventArgs e)
        {
            ClearReport("Формирование отчёта…");
            if (!Core.IsAdmin) return;

            var start = StartPicker.SelectedDate;
            var end = EndPicker.SelectedDate;
            if (!start.HasValue || !end.HasValue || start.Value.Year < 1753 || start.Value > end.Value)
            {
                ClearReport("Укажите обе даты. Начало периода должно быть раньше окончания или совпадать с ним.");
                return;
            }

            try
            {
                using (var db = new BuildEntities())
                {
                    DateTime from = start.Value.Date;
                    DateTime to = end.Value.Date;
                    var contracts = db.Contracts.AsNoTracking()
                        .Include(c => c.RentalRequests.RequestItems.Select(i => i.Machines))
                        .Include(c => c.Payments)
                        .Where(c => c.SignedAt >= from);
                    if (to < DateTime.MaxValue.Date)
                    {
                        DateTime nextDay = to.AddDays(1);
                        contracts = contracts.Where(c => c.SignedAt < nextDay);
                    }
                    rows = contracts.OrderByDescending(c => c.SignedAt).ThenByDescending(c => c.Id)
                        .ToList().Select(c => new RentalReportRow
                        {
                            Number = c.ContractNumber,
                            SignedAt = c.SignedAt,
                            Machines = c.RentalRequests.MachineNames,
                            Status = c.Status,
                            Total = c.TotalAmount,
                            Paid = c.Payments.Where(p => p.IsConfirmed).Sum(p => p.Amount)
                        }).ToList();
                }

                var active = rows.Where(r => r.Status != RentalService.Cancelled).ToList();
                SummaryText.Text = string.Format(Russian,
                    "Договоров: {0}   ·   Сумма без отменённых: {1:N2} ₽   ·   Получено по ним: {2:N2} ₽",
                    rows.Count, active.Sum(r => r.Total), active.Sum(r => r.Paid));
                ReportGrid.ItemsSource = rows;
                EmptyText.Text = "За выбранный период договоров нет";
                EmptyText.Visibility = rows.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
                ExportButton.IsEnabled = rows.Count > 0;
            }
            catch (Exception)
            {
                ClearReport("Не удалось загрузить отчёт. Проверьте подключение к SQL Server и повторите попытку.");
            }
        }

        private void Filter_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (IsLoaded) ClearReport("Нажмите «Сформировать», чтобы применить новый период.");
        }

        private void Dates_Invalid(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
            ClearReport("Введите корректную дату в формате ДД.ММ.ГГГГ.");
        }

        private void ClearReport(string message)
        {
            rows.Clear();
            ReportGrid.ItemsSource = null;
            SummaryText.Text = "";
            EmptyText.Text = message;
            EmptyText.Visibility = Visibility.Visible;
            ExportButton.IsEnabled = false;
        }

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            if (!Core.IsAdmin || rows.Count == 0) return;

            var dialog = new SaveFileDialog
            {
                Filter = "Файлы CSV (*.csv)|*.csv",
                FileName = "Договоры_" + DateTime.Today.ToString("yyyy-MM-dd") + ".csv"
            };
            if (dialog.ShowDialog() != true) return;

            try
            {
                WriteCsv(dialog.FileName);
                Core.Info("Отчёт сохранён.\n" + dialog.FileName);
            }
            catch (IOException)
            {
                Core.Error("Не удалось сохранить файл. Проверьте путь и закройте файл, если он открыт.");
            }
            catch (UnauthorizedAccessException)
            {
                Core.Error("Нет доступа к выбранной папке. Выберите другую папку.");
            }
        }

        private void WriteCsv(string path)
        {
            using (var file = new StreamWriter(path, false, new UTF8Encoding(true)))
            {
                file.WriteLine("Договор;Дата оформления;Техника;Статус;По договору, руб.;Получено, руб.");
                foreach (RentalReportRow row in ReportGrid.Items)
                {
                    file.WriteLine(string.Join(";", CsvText(row.Number), row.SignedAt.ToString("dd.MM.yyyy"),
                        CsvText(row.Machines), CsvText(row.Status), row.Total.ToString("0.00", Russian),
                        row.Paid.ToString("0.00", Russian)));
                }

                var active = rows.Where(r => r.Status != RentalService.Cancelled).ToList();
                file.WriteLine("Итого без отменённых;;;;{0};{1}", active.Sum(r => r.Total).ToString("0.00", Russian),
                    active.Sum(r => r.Paid).ToString("0.00", Russian));
            }
        }

        private static string CsvText(string value)
        {
            string text = value.TrimStart();
            if (text.Length > 0 && "=+-@".Contains(text[0])) value = "'" + value;
            return "\"" + value.Replace("\"", "\"\"") + "\"";
        }
    }

    public class RentalReportRow
    {
        public string Number { get; set; }
        public DateTime SignedAt { get; set; }
        public string Machines { get; set; }
        public string Status { get; set; }
        public decimal Total { get; set; }
        public decimal Paid { get; set; }
    }
}
