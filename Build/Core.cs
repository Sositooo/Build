using System;
using System.Collections.Generic;
using System.Data;                      
using System.Data.Entity;               
using System.Linq;
using System.Security.Cryptography;     
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace Build
{
   
    public static class Core
    {

        public static BuildEntities Db = new BuildEntities();

        // Кто сейчас вошёл в систему (null - никто)
        public static Users CurrentUser;

        public const string ClientRole = "Клиент";
        public static bool IsClient
        {
            get { return CurrentUser != null && IsClientRole(CurrentUser.RoleName); }
        }

        public static bool IsClientRole(string role)
        {
            return role == ClientRole || role == "Пользователь";
        }

        public static bool IsAdmin
        {
            get
            {
                if (CurrentUser == null) return false;
                string role = CurrentUser.RoleName;
                return role == "Администратор" || role == "Менеджер по аренде";
            }
        }

        public static bool IsSystemAdmin
        {
            get { return CurrentUser != null && CurrentUser.RoleName == "Администратор"; }
        }

        public static bool CanManageRentals
        {
            get { return IsAdmin || (CurrentUser != null && CurrentUser.RoleName == "Менеджер"); }
        }

        public static bool CanRecordPayments
        {
            get { return IsAdmin || (CurrentUser != null && CurrentUser.RoleName == "Бухгалтер"); }
        }


        // СООБЩЕНИЯ (вызываются из любой страницы одной строкой)
        public static void Info(string text)
        {
            MessageBox.Show(text, "Build", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public static void Error(string text)
        {
            MessageBox.Show(text, "Ошибка", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // Вопрос "Да/Нет": возвращает true, если пользователь нажал "Да"
        public static bool Ask(string text)
        {
            return MessageBox.Show(text, "Подтверждение", MessageBoxButton.YesNo,
                                   MessageBoxImage.Question) == MessageBoxResult.Yes;
        }


        // ПАРОЛИ: хэширование SHA1. В БД хранится только хэш (40 символов)
        public static string GetHash(string password)
        {
            using (var hash = SHA1.Create())
            {
                return string.Concat(hash.ComputeHash(Encoding.UTF8.GetBytes(password))
                                         .Select(x => x.ToString("X2")));
            }
        }


        // АВТОРИЗАЦИЯ: ищем пользователя по логину и хэшу пароля
        public static Users Login(string login, string password)
        {
            string hash = GetHash(password);
            return Db.Users.FirstOrDefault(u => u.Login == login && u.Password == hash);
        }

       
        // ПРОВЕРКИ ФОРМАТА ДАННЫХ. Каждая возвращает текст ошибки или null, если всё хорошо
        public static string CheckLogin(string login)
        {
            if (!Regex.IsMatch(login, @"^[A-Za-z0-9_]{3,20}$"))
                return "Логин: от 3 до 20 символов, только английские буквы, цифры и _";
            return null;
        }

        // Правила пароля: 6+ символов, только английская раскладка, хотя бы одна цифра
        public static string CheckPassword(string password)
        {
            if (password.Length < 6)
                return "Пароль слишком короткий, должно быть минимум 6 символов!";
            bool english = password.All(c => (c >= '0' && c <= '9') ||
                                             (c >= 'A' && c <= 'Z') || (c >= 'a' && c <= 'z'));
            if (!english)
                return "Используйте только английскую раскладку (буквы и цифры)!";
            if (!password.Any(char.IsDigit))
                return "Добавьте хотя бы одну цифру!";
            return null;
        }

        public static string CheckFio(string fio)
        {
            if (!Regex.IsMatch(fio, @"^[А-Яа-яЁё\- ]{5,100}$") || !fio.Trim().Contains(" "))
                return "ФИО: только русские буквы, пробелы и дефис, минимум имя и фамилия";
            return null;
        }

        // Ограничения на ввод прямо во время набора
        public static void OnlyDigits(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(char.IsDigit);
        }

        public static void OnlyLatin(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(c => (c >= '0' && c <= '9') || (c >= 'A' && c <= 'Z') ||
                                         (c >= 'a' && c <= 'z') || c == '_');
        }

        public static void OnlyLetters(object sender, TextCompositionEventArgs e)
        {
            e.Handled = !e.Text.All(c => char.IsLetter(c) || c == ' ' || c == '-');
        }

        // Плейсхолдер для PasswordBox: прячем/показываем подсказку, лежащую в той же Grid
        public static void PassHint(object sender)
        {
            var box = (PasswordBox)sender;
            var hint = ((Panel)box.Parent).Children[1];
            hint.Visibility = box.Password.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        // КАПЧА: случайная строка из 6 символов (без похожих O/0, l/1/I)
        static Random rnd = new Random();

        public static string NewCaptcha()
        {
            const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghjkmnpqrstuvwxyz23456789";
            var result = new StringBuilder();
            for (int i = 0; i < 6; i++)
                result.Append(chars[rnd.Next(chars.Length)]);
            return result.ToString();
        }


        // СОХРАНЕНИЕ В БД
        public static bool Save()
        {
            try
            {
                Db.SaveChanges();
                return true;
            }
            catch (Exception ex)
            {
                foreach (var entry in Db.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged).ToList())
                {
                    if (entry.State == EntityState.Added) entry.State = EntityState.Detached;
                    else if (entry.State == EntityState.Modified)
                    {
                        entry.CurrentValues.SetValues(entry.OriginalValues);
                        entry.State = EntityState.Unchanged;
                    }
                    else entry.State = EntityState.Unchanged;
                }
                Exception inner = ex;
                while (inner.InnerException != null) inner = inner.InnerException;
                Error("Не удалось сохранить данные:\n" + inner.Message);
                return false;
            }
        }

        // Сбросить все несохранённые правки и заново прочитать данные из БД
        public static void Refresh()
        {
            foreach (var entry in Db.ChangeTracker.Entries().ToList())
            {
                if (entry.State == EntityState.Added) entry.State = EntityState.Detached;
                else entry.Reload();
            }
        }


        // Удаляем записи справочников вместе с зависимыми данными, у которых нет истории аренды.
        static void RemoveAll<T>(DbSet<T> table, IEnumerable<T> items) where T : class
        {
            foreach (var item in items.ToList())
                table.Remove(item);
        }

        public static bool DeleteMachines(List<Machines> machines)
        {
            int[] ids = machines.Select(m => m.Id).ToArray();
            if (Db.RequestItems.Any(i => ids.Contains(i.MachineId)) ||
                Db.HandoverActs.Any(a => ids.Contains(a.MachineId)))
            {
                Error("Эта техника используется в истории аренды. Укажите состояние «Списана», чтобы скрыть её из действующего парка.");
                return false;
            }
            RemoveAll(Db.Machines, machines);
            return true;
        }

        public static bool DeleteCategories(List<MachineCategories> categories)
        {
            int[] ids = categories.Select(c => c.Id).ToArray();
            var machines = Db.Machines.Where(m => ids.Contains(m.CategoryId)).ToList();
            if (!DeleteMachines(machines)) return false;
            RemoveAll(Db.MachineCategories, categories);
            return true;
        }

        public static bool DeleteUsers(List<Users> users)
        {
            int[] ids = users.Select(u => u.Id).ToArray();
            if (!IsSystemAdmin && Db.Users.Any(u => ids.Contains(u.Id) && u.Roles.Name == "Администратор"))
            {
                Error("С учётными записями администраторов работает администратор.");
                return false;
            }
            if (Db.RentalRequests.Any(r => (r.Clients.UserId.HasValue && ids.Contains(r.Clients.UserId.Value)) ||
                    (r.ManagerId.HasValue && ids.Contains(r.ManagerId.Value))) ||
                Db.Contracts.Any(c => ids.Contains(c.ManagerId) ||
                    (c.Clients.UserId.HasValue && ids.Contains(c.Clients.UserId.Value))) ||
                Db.Payments.Any(p => p.AccountantId.HasValue && ids.Contains(p.AccountantId.Value)) ||
                Db.HandoverActs.Any(a => ids.Contains(a.ManagerId)))
            {
                Error("Пользователь указан в документах аренды. Удаление недоступно.");
                return false;
            }
            RemoveAll(Db.Clients, Db.Clients.Where(c => c.UserId.HasValue && ids.Contains(c.UserId.Value)));
            RemoveAll(Db.Users, users);
            return true;
        }
    }


    public partial class Users
    {
        public string RoleName
        {
            get { var role = Core.Db.Roles.Find(RoleId); return role == null ? "" : role.Name; }
        }
    }

    public partial class Machines
    {
        public string CategoryName
        {
            get { var cat = Core.Db.MachineCategories.Find(CategoryId); return cat == null ? "" : cat.Name; }
        }
    }
}
