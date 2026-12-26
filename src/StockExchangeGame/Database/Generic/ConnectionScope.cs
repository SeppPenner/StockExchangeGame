// --------------------------------------------------------------------------------------------------------------------
// <copyright file="ConnectionScope.cs" company="Hämmer Electronics">
//   Copyright (c) All rights reserved.
// </copyright>
// <summary>
//   Opens a connection for the duration of a scope.
// </summary>
// --------------------------------------------------------------------------------------------------------------------

namespace StockExchangeGame.Database.Generic;

using System;
using System.Data;
using System.Data.SQLite;

/// <summary>
/// Opens a connection if it is closed and closes it again on dispose. An already open connection,
/// for example inside of a running transaction, is left open for its owner.
/// </summary>
public sealed class ConnectionScope : IDisposable
{
    private readonly SQLiteConnection connection;
    private readonly bool ownsConnection;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConnectionScope"/> class.
    /// </summary>
    /// <param name="connection">The connection.</param>
    public ConnectionScope(SQLiteConnection connection)
    {
        this.connection = connection;
        this.ownsConnection = connection.State == ConnectionState.Closed;

        if (this.ownsConnection)
        {
            connection.Open();
        }
    }

    /// <inheritdoc cref="IDisposable"/>
    public void Dispose()
    {
        if (this.ownsConnection)
        {
            this.connection.Close();
        }
    }
}
