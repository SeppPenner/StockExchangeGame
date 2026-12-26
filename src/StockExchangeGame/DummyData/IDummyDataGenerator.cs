namespace StockExchangeGame.DummyData
{
    using System;

    public interface IDummyDataGenerator
    {
        /// <summary>
        /// Replaces the content of all tables by the start data of a new game.
        /// </summary>
        /// <param name="playerName">The player name.</param>
        /// <param name="gameDate">The date of the newest price in the history.</param>
        void GenerateDummyData(string playerName, DateTime gameDate);
    }
}
