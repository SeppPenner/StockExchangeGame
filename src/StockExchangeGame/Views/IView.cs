namespace StockExchangeGame.Views
{
    public interface IView
    {
        bool CanClose();

        /// <summary>Reads the current data from the game engine and keeps selection and scroll position.</summary>
        void RefreshData();

        /// <summary>Sets all texts in the current language.</summary>
        void ApplyLanguage();
    }
}
