using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Build.Pages
{
    public partial class RentalDetailsPage : Page
    {
        private readonly int requestId;
        private bool hasPayment;

        public RentalDetailsPage(int id)
        {
            requestId = id;
            InitializeComponent();
            Title = "Заявка № " + id;
            PaymentBox.ItemsSource = RentalService.PaymentMethods;
            ConditionBox.ItemsSource = RentalService.ReturnConditions;
            CultureInfo culture = CultureInfo.GetCultureInfo("ru-RU");
            ChargeBox.PreviewTextInput += (sender, e) =>
                e.Handled = !e.Text.All(c => char.IsDigit(c) || c.ToString() == culture.NumberFormat.NumberDecimalSeparator);
            Loaded += (sender, e) => ShowDetails();
        }

        private void ShowDetails()
        {
            var request = RentalService.GetRequests(requestId).FirstOrDefault();
            if (request == null)
            {
                HeaderText.Text = "Заявка недоступна";
                ReviewPanel.Visibility = PayPanel.Visibility = CancelPanel.Visibility = ActPanel.Visibility = Visibility.Collapsed;
                return;
            }

            var client = request.Clients;
            var contract = request.Contracts.FirstOrDefault();
            string status = request.ContractStatus;
            int days = RentalService.RentDays(request.RentStart, request.RentEnd);
            HeaderText.Text = "Заявка № " + request.Id + " · " + request.Status;
            PeriodText.Text = string.Format("{0:dd.MM.yyyy} — {1:dd.MM.yyyy} · {2} дн.", request.RentStart, request.RentEnd, days);
            ClientText.Text = client.FullName + " · " + client.Phone;
            if (!string.IsNullOrWhiteSpace(client.CompanyName)) ClientText.Text += "\n" + client.CompanyName;
            if (Core.CanManageRentals)
            {
                string documentLabel = client.ClientType == "Юридическое лицо" ? "ИНН " : "Паспорт ";
                ClientText.Text += "\n" + documentLabel + client.DocumentData;
                if (!string.IsNullOrWhiteSpace(client.Email)) ClientText.Text += " · " + client.Email;
            }
            DeliveryText.Text = string.IsNullOrWhiteSpace(request.DeliveryAddress) ? "Самовывоз" : "Доставка · " + request.DeliveryAddress;
            ReasonText.Text = request.RejectReason;
            ReasonText.Visibility = string.IsNullOrWhiteSpace(request.RejectReason) ? Visibility.Collapsed : Visibility.Visible;

            ItemsList.ItemsSource = request.RequestItems.Select(i =>
                string.Format("{0} {1} · {2} · {3:N2} ₽/сутки",
                    i.Machines.Name, i.Machines.Model, i.Machines.InventoryNumber, i.DailyPrice)).ToList();
            decimal cost = contract == null ? request.RequestItems.Sum(i => i.DailyPrice) * days : contract.TotalAmount;
            CostText.Text = string.Format("Стоимость аренды — {0:N2} ₽", cost);

            ContractText.Text = contract == null ? "Договор ещё не оформлен" : "Договор " + contract.ContractNumber;
            ContractStatusText.Text = contract == null ? "" : string.Format("{0} · от {1:dd.MM.yyyy}", status, contract.SignedAt);
            var payment = contract == null ? null : contract.Payments.FirstOrDefault();
            hasPayment = payment != null && payment.IsConfirmed;
            if (payment == null)
                PaymentText.Text = status == RentalService.WaitingPayment ? "Оплата пока не подтверждена." : "";
            else
                PaymentText.Text = string.Format("{0} · {1:N2} ₽\n{2} · {3:dd.MM.yyyy HH:mm}",
                    hasPayment ? "Полученная оплата" : "Платёж на проверке", payment.Amount, payment.PaymentMethod, payment.PaidAt);

            ActsPanel.Visibility = contract != null && contract.HandoverActs.Any() ? Visibility.Visible : Visibility.Collapsed;
            ActsList.ItemsSource = contract == null ? null : contract.HandoverActs.OrderBy(a => a.Id).Select(ActText).ToList();

            ReviewPanel.Visibility = Core.CanManageRentals && request.Status == RentalService.Submitted ? Visibility.Visible : Visibility.Collapsed;
            PayPanel.Visibility = Core.CanRecordPayments && status == RentalService.WaitingPayment ? Visibility.Visible : Visibility.Collapsed;
            CancelPanel.Visibility = Core.CanManageRentals &&
                (status == RentalService.WaitingPayment || status == RentalService.Paid) ? Visibility.Visible : Visibility.Collapsed;
            ActPanel.Visibility = Core.CanManageRentals && (status == RentalService.Paid || status == RentalService.Issued)
                ? Visibility.Visible : Visibility.Collapsed;
            IssueButton.Visibility = status == RentalService.Paid ? Visibility.Visible : Visibility.Collapsed;
            ReturnPanel.Visibility = status == RentalService.Issued ? Visibility.Visible : Visibility.Collapsed;
        }

        private string ActText(HandoverActs act)
        {
            string text = string.Format("{0} · {1:dd.MM.yyyy HH:mm}\n{2} · {3}",
                act.ActType, act.ActDate, act.Machines.InventoryNumber, act.ConditionState);
            if (!string.IsNullOrWhiteSpace(act.Notes)) text += "\n" + act.Notes;
            if (act.ExtraCharge > 0) text += string.Format("\nДоплата по акту — {0:N2} ₽", act.ExtraCharge);
            return text;
        }

        private void Approve_Click(object sender, RoutedEventArgs e)
        {
            if (Core.Ask("Одобрить заявку и забронировать технику?"))
            {
                RentalService.Review(requestId, true, null);
                ShowDetails();
            }
        }

        private void Reject_Click(object sender, RoutedEventArgs e)
        {
            if (Core.Ask("Отклонить выбранную заявку?"))
            {
                RentalService.Review(requestId, false, RejectBox.Text);
                ShowDetails();
            }
        }

        private void Pay_Click(object sender, RoutedEventArgs e)
        {
            if (PaymentBox.SelectedItem == null)
            {
                Core.Error("Выберите способ оплаты.");
                return;
            }
            if (Core.Ask("Подтвердить получение полной суммы договора?"))
            {
                RentalService.RecordPayment(requestId, (string)PaymentBox.SelectedItem);
                ShowDetails();
            }
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            string question = hasPayment
                ? "Подтверждаете, что вернули клиенту оплату и хотите отменить договор?"
                : "Отменить договор и снять бронь?";
            if (Core.Ask(question))
            {
                RentalService.CancelContract(requestId, CancelBox.Text, hasPayment);
                ShowDetails();
            }
        }

        private void Issue_Click(object sender, RoutedEventArgs e)
        {
            if (Core.Ask("Подтвердить выдачу техники клиенту?"))
            {
                if (RentalService.RecordAct(requestId, false, null, NotesBox.Text.Trim(), 0))
                    NotesBox.Clear();
                ShowDetails();
            }
        }

        private void Return_Click(object sender, RoutedEventArgs e)
        {
            if (ConditionBox.SelectedItem == null)
            {
                Core.Error("Выберите состояние техники при возврате.");
                return;
            }

            decimal charge = 0;
            string value = ChargeBox.Text.Trim();
            if (value != "" && (!decimal.TryParse(value, NumberStyles.AllowDecimalPoint,
                    CultureInfo.GetCultureInfo("ru-RU"), out charge) ||
                    charge < 0 || charge > 9999999999.99m || decimal.Round(charge, 2) != charge))
            {
                Core.Error("Введите доплату от 0 до 9 999 999 999,99 ₽, не больше двух знаков после запятой.");
                return;
            }
            if (Core.Ask("Подтвердить возврат техники и закрыть договор?"))
            {
                RentalService.RecordAct(requestId, true, (string)ConditionBox.SelectedItem, NotesBox.Text.Trim(), charge);
                ShowDetails();
            }
        }
    }
}
