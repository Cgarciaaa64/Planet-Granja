namespace ImperioAnimal.Core
{
    /// <summary>Dinero disponible, en céntimos. Permite cobrar sin saber cómo se lleva la contabilidad.</summary>
    public interface IWallet
    {
        bool CanPay(long cents);

        /// <param name="cents">Positivo ingresa, negativo gasta.</param>
        void Move(long cents);
    }
}
