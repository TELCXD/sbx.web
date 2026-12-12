using System.Data;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;

namespace Sbx.Infrastructure.Data;

public sealed class DbSession(string connectionString, ICurrentUser currentUser) : IDbSession
{
    private readonly object _connectionLock = new();
    private readonly SemaphoreSlim _openLock = new(1, 1);
    private SqlConnection? _connection;
    private SqlTransaction? _transaction;

    public IDbConnection Connection
    {
        get
        {
            lock (_connectionLock)
            {
                return _connection ??= new SqlConnection(connectionString);
            }
        }
    }

    public IDbTransaction? Transaction => _transaction;
    public bool HasActiveTransaction => _transaction is not null;
    public int? TenantId => currentUser.TenantId;
    public int? IdTienda => currentUser.IdTienda;

    public async Task OpenAsync(CancellationToken cancellationToken)
    {
        var connection = (SqlConnection)Connection;
        if (connection.State == ConnectionState.Open)
        {
            return;
        }

        await _openLock.WaitAsync(cancellationToken);
        try
        {
            if (connection.State != ConnectionState.Open)
            {
                await connection.OpenAsync(cancellationToken);
            }
        }
        finally
        {
            _openLock.Release();
        }
    }

    public async Task BeginTransactionAsync(CancellationToken cancellationToken)
    {
        await OpenAsync(cancellationToken);
        if (_transaction is not null)
        {
            throw new InvalidOperationException("Ya existe una transacción activa.");
        }

        _transaction = (SqlTransaction)await ((SqlConnection)Connection)
            .BeginTransactionAsync(cancellationToken);
    }

    public async Task CommitAsync(CancellationToken cancellationToken)
    {
        if (_transaction is null)
        {
            throw new InvalidOperationException("No hay una transacción activa.");
        }

        await _transaction.CommitAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async Task RollbackAsync(CancellationToken cancellationToken)
    {
        if (_transaction is null)
        {
            return;
        }

        await _transaction.RollbackAsync(cancellationToken);
        await _transaction.DisposeAsync();
        _transaction = null;
    }

    public async ValueTask DisposeAsync()
    {
        if (_transaction is not null)
        {
            await _transaction.DisposeAsync();
            _transaction = null;
        }

        if (_connection is not null)
        {
            await _connection.DisposeAsync();
        }

        _openLock.Dispose();
    }
}
