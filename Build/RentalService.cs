using System;
using System.Collections.Generic;
using System.Data.Entity;
using System.Data.Entity.Infrastructure;
using System.Linq;
using System.Transactions;

namespace Build
{
    public static class RentalService
    {
        public const string Working = "Исправна";
        public const string Submitted = "Подана";
        public const string Approved = "Одобрена";
        public const string Rejected = "Отказ";
        public const string WaitingPayment = "Ожидает оплаты";
        public const string Paid = "Оформлен";
        public const string Issued = "Выдан";
        public const string Closed = "Закрыт";
        public const string Cancelled = "Отменён";

        public static readonly string[] PaymentMethods = { "Карта", "Наличные", "Безналичный расчёт" };
        public static readonly string[] ReturnConditions = { Working, "Требует ремонта", "Повреждена" };

        public static int RentDays(DateTime start, DateTime end)
        {
            return (end.Date - start.Date).Days + 1;
        }

        public static Clients GetClient()
        {
            using (var db = new BuildEntities())
            {
                int userId = Core.CurrentUser.Id;
                return db.Clients.AsNoTracking().Where(c => c.UserId == userId)
                    .OrderByDescending(c => c.Id).FirstOrDefault();
            }
        }

        public static List<RentalRequests> GetRequests(int? requestId = null)
        {
            using (var db = new BuildEntities())
            {
                var requests = db.RentalRequests.AsNoTracking()
                    .Include(r => r.Clients)
                    .Include(r => r.RequestItems.Select(i => i.Machines))
                    .Include(r => r.Contracts.Select(c => c.Payments))
                    .Include(r => r.Contracts.Select(c => c.HandoverActs.Select(a => a.Machines)));

                if (!Core.CanManageRentals && !Core.CanRecordPayments)
                {
                    int userId = Core.CurrentUser.Id;
                    requests = requests.Where(r => r.Clients.UserId == userId);
                }

                if (requestId.HasValue)
                    requests = requests.Where(r => r.Id == requestId.Value);

                return requests.OrderByDescending(r => r.Id).ToList();
            }
        }

        public static bool Submit(int machineId, DateTime start, DateTime end, string address, Clients details)
        {
            if (!Core.IsClient) return false;

            return SaveChanges(db =>
            {
                int days = RentDays(start, end);
                var machine = db.Machines.Find(machineId);
                if (machine == null || machine.Status != Working)
                    return "Техника сейчас недоступна для аренды.";
                if (start.Date < DateTime.Today || end.Date < start.Date || days > 365)
                    return "Выберите даты с сегодняшнего дня и срок до 365 суток.";
                if (days < machine.MinRentDays)
                    return "Минимальный срок аренды этой техники: " + machine.MinRentDays + " дн.";
                if (IsReserved(db, new[] { machineId }, start, end, 0))
                    return "На выбранные даты техника уже забронирована.";

                int userId = Core.CurrentUser.Id;
                var client = db.Clients.Where(c => c.UserId == userId).OrderByDescending(c => c.Id).FirstOrDefault();
                // Для изменённых реквизитов создаём новый профиль, чтобы старые договоры сохранили свои данные.
                if (client == null || client.FullName != Core.CurrentUser.FullName ||
                    client.ClientType != details.ClientType || client.CompanyName != details.CompanyName ||
                    client.Phone != details.Phone || client.Email != details.Email ||
                    client.DocumentData != details.DocumentData || client.Address != details.Address)
                {
                    client = new Clients
                    {
                        UserId = userId,
                        FullName = Core.CurrentUser.FullName,
                        ClientType = details.ClientType,
                        CompanyName = details.CompanyName,
                        Phone = details.Phone,
                        Email = details.Email,
                        DocumentData = details.DocumentData,
                        Address = details.Address
                    };
                    db.Clients.Add(client);
                }

                var request = new RentalRequests
                {
                    Clients = client,
                    CreatedAt = DateTime.Now,
                    RentStart = start.Date,
                    RentEnd = end.Date,
                    DeliveryAddress = address,
                    Status = Submitted
                };
                request.RequestItems.Add(new RequestItems { MachineId = machineId, DailyPrice = machine.DailyPrice });
                db.RentalRequests.Add(request);
                return null;
            });
        }

        public static bool Review(int requestId, bool approve, string reason)
        {
            if (!Core.CanManageRentals) return false;

            return SaveChanges(db =>
            {
                var request = db.RentalRequests.Find(requestId);
                if (request == null || request.Status != Submitted || request.Contracts.Any())
                    return "Эта заявка уже обработана.";
                if (!approve && string.IsNullOrWhiteSpace(reason))
                    return "Укажите причину отказа.";

                if (approve)
                {
                    var items = request.RequestItems.ToList();
                    if (items.Count == 0 || items.Any(i => i.Machines.Status != Working))
                        return "В заявке нет исправной техники. Отклоните заявку с пояснением.";
                    if (request.RentStart.Date < DateTime.Today)
                        return "Дата начала прошла. Отклоните заявку с пояснением.";

                    int[] ids = items.Select(i => i.MachineId).ToArray();
                    if (IsReserved(db, ids, request.RentStart, request.RentEnd, request.Id))
                        return "На эти даты уже оформлен другой договор по выбранной технике.";

                    decimal total = items.Sum(i => i.DailyPrice) * RentDays(request.RentStart, request.RentEnd);
                    if (total <= 0 || total > 9999999999.99m)
                        return "Сумма договора выходит за допустимые пределы.";

                    db.Contracts.Add(new Contracts
                    {
                        RequestId = request.Id,
                        ClientId = request.ClientId,
                        ManagerId = Core.CurrentUser.Id,
                        ContractNumber = "BLD-" + request.Id.ToString("D6"),
                        SignedAt = DateTime.Now,
                        TotalAmount = total,
                        Status = WaitingPayment
                    });
                }

                request.ManagerId = Core.CurrentUser.Id;
                request.Status = approve ? Approved : Rejected;
                request.RejectReason = approve ? null : reason.Trim();
                return null;
            });
        }

        public static bool RecordPayment(int requestId, string method)
        {
            if (!Core.CanRecordPayments) return false;

            return SaveChanges(db =>
            {
                var contract = db.Contracts.FirstOrDefault(c => c.RequestId == requestId);
                if (contract == null || contract.Status != WaitingPayment)
                    return "Договор больше не ожидает оплаты.";
                if (contract.RentalRequests.RentEnd < DateTime.Today)
                    return "Срок аренды по этому договору истёк.";
                if (!PaymentMethods.Contains(method))
                    return "Выберите способ оплаты.";

                var payment = contract.Payments.FirstOrDefault();
                if (payment == null)
                {
                    payment = new Payments { ContractId = contract.Id };
                    db.Payments.Add(payment);
                }
                if (payment.IsConfirmed)
                    return "Оплата уже записана.";

                payment.Amount = contract.TotalAmount;
                payment.PaymentMethod = method;
                payment.PaidAt = DateTime.Now;
                payment.IsConfirmed = true;
                payment.AccountantId = Core.CurrentUser.Id;
                contract.Status = Paid;
                return null;
            });
        }

        public static bool CancelContract(int requestId, string reason, bool paymentReturned)
        {
            if (!Core.CanManageRentals) return false;

            return SaveChanges(db =>
            {
                var contract = db.Contracts.FirstOrDefault(c => c.RequestId == requestId);
                if (contract == null || (contract.Status != WaitingPayment && contract.Status != Paid) ||
                    contract.HandoverActs.Any(a => a.ActType == "Выдача"))
                    return "Договор можно отменить до выдачи техники.";
                if (string.IsNullOrWhiteSpace(reason))
                    return "Укажите причину отмены.";
                bool hasPayment = contract.Payments.Any(p => p.IsConfirmed);
                if (hasPayment && !paymentReturned)
                    return "Перед отменой подтвердите, что оплата возвращена клиенту.";

                contract.Status = Cancelled;
                contract.RentalRequests.RejectReason = hasPayment ? "Оплата возвращена. " + reason.Trim() : reason.Trim();
                return null;
            });
        }

        public static bool RecordAct(int requestId, bool isReturn, string condition, string notes, decimal charge)
        {
            if (!Core.CanManageRentals) return false;

            return SaveChanges(db =>
            {
                var contract = db.Contracts.FirstOrDefault(c => c.RequestId == requestId);
                string requiredStatus = isReturn ? Issued : Paid;
                if (contract == null || contract.Status != requiredStatus)
                    return "Состояние договора изменилось. Обновите список.";

                var request = contract.RentalRequests;
                var items = request.RequestItems.ToList();
                if (items.Count == 0)
                    return "В договоре нет техники.";
                if (isReturn && (!ReturnConditions.Contains(condition) || charge < 0))
                    return "Проверьте состояние техники и сумму доплаты.";
                if (!isReturn)
                {
                    if (!contract.Payments.Any(p => p.IsConfirmed && p.Amount >= contract.TotalAmount))
                        return "Сначала подтвердите оплату.";
                    if (DateTime.Today < request.RentStart || DateTime.Today > request.RentEnd)
                        return "Выдача возможна в даты, указанные в договоре.";
                    if (items.Any(i => i.Machines.Status != Working))
                        return "Перед выдачей проверьте состояние техники.";

                    int[] ids = items.Select(i => i.MachineId).ToArray();
                    if (db.HandoverActs.Any(a => ids.Contains(a.MachineId) &&
                        a.ActType == "Выдача" && a.Contracts.Status == Issued && a.ContractId != contract.Id))
                        return "Техника ещё не возвращена по другому договору.";
                }

                foreach (var item in items)
                {
                    db.HandoverActs.Add(new HandoverActs
                    {
                        ContractId = contract.Id,
                        MachineId = item.MachineId,
                        ActType = isReturn ? "Возврат" : "Выдача",
                        ActDate = DateTime.Now,
                        ManagerId = Core.CurrentUser.Id,
                        ConditionState = isReturn ? condition : Working,
                        Notes = notes,
                        ExtraCharge = isReturn ? charge : 0
                    });
                    if (isReturn && condition != Working && item.Machines.Status == Working)
                        item.Machines.Status = "На обслуживании";
                }

                contract.Status = isReturn ? Closed : Issued;
                return null;
            });
        }

        private static bool IsReserved(BuildEntities db, int[] machineIds, DateTime start, DateTime end, int requestId)
        {
            DateTime today = DateTime.Today;
            return db.Contracts.Any(c => c.RequestId != requestId && c.Status != Cancelled &&
                c.Status != Closed && c.RentalRequests.RequestItems.Any(i => machineIds.Contains(i.MachineId)) &&
                ((c.RentalRequests.RentStart <= end && c.RentalRequests.RentEnd >= start) ||
                 (c.Status == Issued && c.RentalRequests.RentEnd < today)));
        }

        private static bool SaveChanges(Func<BuildEntities, string> change)
        {
            try
            {
                // Проверка дат и сохранение выполняются вместе, в одной транзакции.
                string error;
                using (var db = new BuildEntities())
                using (var transaction = new TransactionScope())
                {
                    ((IObjectContextAdapter)db).ObjectContext.Connection.Open();
                    error = change(db);
                    if (error == null)
                    {
                        db.SaveChanges();
                        transaction.Complete();
                    }
                }
                if (error != null)
                {
                    Core.Error(error);
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                Core.Error("Не удалось сохранить данные аренды. Обновите список и повторите действие.\n" +
                           ex.GetBaseException().Message);
                return false;
            }
        }
    }

    public partial class RentalRequests
    {
        public string MachineNames
        {
            get { return string.Join(", ", RequestItems.Select(i => i.Machines.Name + " " + i.Machines.Model)); }
        }

        public string ContractNumber
        {
            get { return Contracts.Select(c => c.ContractNumber).FirstOrDefault() ?? ""; }
        }

        public string ContractStatus
        {
            get { return Contracts.Select(c => c.Status).FirstOrDefault() ?? ""; }
        }
    }
}
