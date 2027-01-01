using System;
using System.Globalization;

namespace ImperioAnimal.Economy
{
    /// <summary>El dinero se guarda en céntimos enteros: con decimales, miles de operaciones acumularían errores.</summary>
    public static class Money
    {
        static readonly NumberFormatInfo Format = new NumberFormatInfo { NumberGroupSeparator = ".", NumberDecimalSeparator = ",", NumberGroupSizes = new[] { 3 } };

        public static long FromEuros(double euros) => (long)Math.Round(euros * 100.0);

        /// <summary>«1.234 €», o con céntimos si los hay y la cantidad es pequeña.</summary>
        public static string Text(long cents)
        {
            bool whole = cents % 100 == 0 || Math.Abs(cents) >= 100000;
            return (cents / 100m).ToString(whole ? "#,0" : "#,0.00", Format) + " €";
        }

        /// <summary>Con signo, para movimientos.</summary>
        public static string Signed(long cents) => (cents > 0 ? "+" : string.Empty) + Text(cents);
    }
}
