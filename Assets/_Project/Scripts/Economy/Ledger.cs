using System;
using System.Collections.Generic;
using System.Linq;

namespace ImperioAnimal.Economy
{
    /// <summary>El orden forma parte de las partidas guardadas: las categorías nuevas van al final.</summary>
    public enum MoneyCategory
    {
        Wholesale,
        Shop,
        Construction,
        Animals,
        Feed,
        Water,
        Care,
        Upkeep,
        Breeding,
    }

    /// <summary>Movimientos de un día, sumados por categoría. Positivo es ingreso.</summary>
    [Serializable]
    public sealed class DaySummary
    {
        public int day;
        public long[] amounts = new long[Ledger.CategoryCount];

        public long Income => amounts.Where(a => a > 0).Sum();
        public long Expenses => -amounts.Where(a => a < 0).Sum();
        public long Result => amounts.Sum();

        public long this[MoneyCategory category] => (int)category < amounts.Length ? amounts[(int)category] : 0;
    }

    /// <summary>Saldo y contabilidad diaria. Todo el dinero del juego pasa por aquí.</summary>
    public sealed class Ledger
    {
        public static readonly int CategoryCount = Enum.GetValues(typeof(MoneyCategory)).Length;
        const int HistoryDays = 30;

        readonly List<DaySummary> _history = new List<DaySummary>();

        public Ledger(long balance) => Balance = balance;

        public long Balance { get; private set; }
        public DaySummary Today { get; private set; } = new DaySummary { day = 1 };
        /// <summary>Días cerrados, del más antiguo al más reciente.</summary>
        public IReadOnlyList<DaySummary> History => _history;

        public event Action Changed;

        public bool CanPay(long cents) => cents <= 0 || Balance >= cents;

        /// <summary>Anota un movimiento. Los gastos obligatorios pueden dejar el saldo en negativo.</summary>
        public void Record(long cents, MoneyCategory category)
        {
            if (cents == 0)
                return;
            Balance += cents;
            Today.amounts[(int)category] += cents;
            Changed?.Invoke();
        }

        public DaySummary CloseDay()
        {
            DaySummary closed = Today;
            _history.Add(closed);
            if (_history.Count > HistoryDays)
                _history.RemoveAt(0);
            Today = new DaySummary { day = closed.day + 1 };
            Changed?.Invoke();
            return closed;
        }

        public void Restore(long balance, DaySummary today, IEnumerable<DaySummary> history)
        {
            Balance = balance;
            Today = Complete(today);
            _history.Clear();
            _history.AddRange(history.Select(Complete));
            Changed?.Invoke();
        }

        /// <summary>Una partida antigua puede tener menos categorías que esta versión.</summary>
        static DaySummary Complete(DaySummary day)
        {
            if (day.amounts.Length < CategoryCount)
                Array.Resize(ref day.amounts, CategoryCount);
            return day;
        }
    }
}
