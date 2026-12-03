using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace Build.Pages
{
    public partial class BookingPage : Page
    {
        private readonly Machines machine;

        public BookingPage(Machines selectedMachine)
        {
            machine = selectedMachine;
            InitializeComponent();

            MachineText.Text = machine.Name + " " + machine.Model;
            DescriptionText.Text = machine.Description;
            DescriptionText.Visibility = string.IsNullOrWhiteSpace(machine.Description) ? Visibility.Collapsed : Visibility.Visible;
            RateText.Text = string.Format("{0:N2} ₽/сутки · минимум {1} дн.", machine.DailyPrice, machine.MinRentDays);
            DepositText.Text = string.Format("Залог при выдаче — {0:N2} ₽", machine.DepositAmount);
            StartPicker.DisplayDateStart = DateTime.Today;
            EndPicker.DisplayDateStart = DateTime.Today;
            StartPicker.SelectedDate = DateTime.Today;
            EndPicker.SelectedDate = DateTime.Today.AddDays(Math.Max(1, Math.Min(machine.MinRentDays, 365)) - 1);
            ClientTypeBox.ItemsSource = new[] { "Физическое лицо", "Юридическое лицо" };
            DocumentBox.PreviewTextInput += Core.OnlyDigits;

            var client = RentalService.GetClient();
            ClientTypeBox.SelectedIndex = client != null && client.ClientType == "Юридическое лицо" ? 1 : 0;
            if (client != null)
            {
                CompanyBox.Text = client.CompanyName;
                PhoneBox.Text = client.Phone;
                EmailBox.Text = client.Email;
                DocumentBox.Text = client.DocumentData;
                AddressBox.Text = client.Address;
            }
        }

        private void ClientType_Changed(object sender, SelectionChangedEventArgs e)
        {
            bool company = ClientTypeBox.SelectedIndex == 1;
            CompanyPanel.Visibility = company ? Visibility.Visible : Visibility.Collapsed;
            DocumentLabel.Text = company ? "ИНН организации" : "Серия и номер паспорта";
        }

        private void Dates_Changed(object sender, SelectionChangedEventArgs e)
        {
            if (TotalText == null || !StartPicker.SelectedDate.HasValue || !EndPicker.SelectedDate.HasValue)
            {
                if (TotalText != null) TotalText.Text = "Выберите даты аренды.";
                return;
            }

            int days = RentalService.RentDays(StartPicker.SelectedDate.Value, EndPicker.SelectedDate.Value);
            if (days < machine.MinRentDays || days > 365)
                TotalText.Text = "Допустимый срок — от " + machine.MinRentDays + " до 365 суток.";
            else
                TotalText.Text = string.Format("Аренда за {0} дн. — {1:N2} ₽", days, days * machine.DailyPrice);
        }

        private void Dates_Invalid(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
            ((DatePicker)sender).SelectedDate = null;
            Core.Error("Введите корректную дату аренды. Она должна быть не раньше сегодняшнего дня.");
        }

        private void Submit_Click(object sender, RoutedEventArgs e)
        {
            var start = StartPicker.SelectedDate;
            var end = EndPicker.SelectedDate;
            if (!start.HasValue || !end.HasValue)
            {
                Core.Error("Укажите обе даты аренды.");
                return;
            }

            bool company = ClientTypeBox.SelectedIndex == 1;
            string phone = PhoneBox.Text.Trim();
            string email = EmailBox.Text.Trim();
            string document = DocumentBox.Text.Trim();
            int digits = phone.Count(c => c >= '0' && c <= '9');
            if (digits < 10 || digits > 15 || !Regex.IsMatch(phone, @"^\+?[0-9 ()-]+$"))
            {
                Core.Error("Проверьте телефон. Номер должен содержать от 10 до 15 цифр.");
                return;
            }
            if (email != "" && !Regex.IsMatch(email, @"^[^\s@]+@[^\s@]+\.[^\s@]+$"))
            {
                Core.Error("Проверьте адрес электронной почты.");
                return;
            }
            if (!Regex.IsMatch(document, @"^[0-9]{10}$") || (company && CompanyBox.Text.Trim() == ""))
            {
                Core.Error(company ? "Укажите название организации и ИНН из 10 цифр." :
                    "Введите серию и номер паспорта (10 цифр без пробелов).");
                return;
            }

            var details = new Clients
            {
                ClientType = (string)ClientTypeBox.SelectedItem,
                CompanyName = company ? CompanyBox.Text.Trim() : null,
                Phone = phone,
                Email = email == "" ? null : email,
                DocumentData = document,
                Address = string.IsNullOrWhiteSpace(AddressBox.Text) ? null : AddressBox.Text.Trim()
            };
            if (RentalService.Submit(machine.Id, start.Value, end.Value, DeliveryBox.Text.Trim(), details))
            {
                Core.Info("Заявка отправлена. Её статус доступен в разделе «Мои заявки».");
                NavigationService.GoBack();
            }
        }
    }
}
