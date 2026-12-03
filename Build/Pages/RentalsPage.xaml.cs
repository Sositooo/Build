using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Build.Pages
{
    public partial class RentalsPage : Page
    {
        private List<RentalRequests> requests = new List<RentalRequests>();

        public RentalsPage(bool isHomePage)
        {
            InitializeComponent();
            if (isHomePage) Tag = "root";
            if (Core.IsClient)
            {
                Title = "Мои заявки";
                ClientColumn.Visibility = Visibility.Collapsed;
            }
            else
            {
                SearchBox.Tag = "№, клиент, техника или инв. номер";
                SearchBox.ToolTip = "Поиск по номеру заявки или договора, клиенту, названию, модели и инвентарному номеру техники";
            }

            StatusBox.ItemsSource = new[] { "Все статусы", RentalService.Submitted, RentalService.Approved,
                RentalService.Rejected, "Черновик", RentalService.WaitingPayment, RentalService.Paid,
                RentalService.Issued, RentalService.Closed, RentalService.Cancelled };
            StatusBox.SelectedIndex = 0;
            Loaded += Reload_Click;
        }

        private void Reload_Click(object sender, RoutedEventArgs e)
        {
            requests = RentalService.GetRequests();
            UpdateList();
        }

        private void Filter_Changed(object sender, RoutedEventArgs e)
        {
            if (IsInitialized) UpdateList();
        }

        private void UpdateList()
        {
            string search = SearchBox.Text.Trim();
            string status = StatusBox.SelectedItem as string;
            var start = StartPicker.SelectedDate;
            var end = EndPicker.SelectedDate;
            if (start.HasValue && end.HasValue && start.Value > end.Value)
            {
                RequestsGrid.ItemsSource = null;
                EmptyText.Text = "Начало периода должно быть раньше окончания или совпадать с ним.";
                EmptyText.Visibility = Visibility.Visible;
                CountText.Text = "";
                return;
            }
            bool showClient = !Core.IsClient;
            var list = requests.Where(r =>
                (StatusBox.SelectedIndex <= 0 || r.Status == status || r.ContractStatus == status) &&
                (!start.HasValue || r.RentEnd >= start.Value) &&
                (!end.HasValue || r.RentStart <= end.Value) &&
                (search == "" || r.Id.ToString().Contains(search) ||
                 Contains(r.MachineNames, search) || Contains(r.ContractNumber, search) ||
                 r.RequestItems.Any(i => Contains(i.Machines.InventoryNumber, search)) ||
                 (showClient && Contains(r.Clients.FullName, search)))).ToList();
            RequestsGrid.ItemsSource = list;
            CountText.Text = "Заявок: " + list.Count;
            EmptyText.Text = "Заявки не найдены";
            EmptyText.Visibility = list.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        private static bool Contains(string text, string search)
        {
            return text.IndexOf(search, StringComparison.CurrentCultureIgnoreCase) >= 0;
        }

        private void Reset_Click(object sender, RoutedEventArgs e)
        {
            SearchBox.Clear();
            StatusBox.SelectedIndex = 0;
            StartPicker.SelectedDate = null;
            EndPicker.SelectedDate = null;
        }

        private void Dates_Invalid(object sender, DatePickerDateValidationErrorEventArgs e)
        {
            e.ThrowException = false;
            Core.Error("Введите корректную дату в формате ДД.ММ.ГГГГ.");
        }
        private void Open_Click(object sender, RoutedEventArgs e)
        {
            var request = RequestsGrid.SelectedItem as RentalRequests;
            if (request == null)
            {
                Core.Error("Выберите заявку в таблице.");
                return;
            }
            NavigationService.Navigate(new RentalDetailsPage(request.Id));
        }

        private void RequestsGrid_DoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (ItemsControl.ContainerFromElement(RequestsGrid, (DependencyObject)e.OriginalSource) is DataGridRow)
                Open_Click(sender, e);
        }
    }
}
