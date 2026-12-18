using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Domain.Configuration;
using Sbx.Domain.Identity;

namespace Sbx.UnitTests;

public class ConfigurationCommandsTests
{
    private static readonly DateTime NowValue = new(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateRangoAsync_NormalizesPrefixAndSetsAudit()
    {
        var repository = new FakeRangoRepository();
        var commands = CreateCommands(rangos: repository);

        await commands.CreateRangoAsync(ValidRango() with { Prefijo = "  fv  " }, CancellationToken.None);

        Assert.NotNull(repository.LastRequest);
        Assert.Equal("FV", repository.LastRequest.Prefijo);
        Assert.Equal(2, repository.LastIdUserAction);
        Assert.Equal(NowValue, repository.LastNow);
    }

    [Fact]
    public async Task CreateRangoAsync_RejectsInvalidRange()
    {
        var repository = new FakeRangoRepository();
        var commands = CreateCommands(rangos: repository);

        await Assert.ThrowsAsync<ArgumentException>(() => commands.CreateRangoAsync(
            ValidRango() with { NumeroHasta = 1 },
            CancellationToken.None));

        Assert.Null(repository.LastRequest);
    }

    [Fact]
    public async Task CreateParametroAsync_RejectsDuplicateName()
    {
        var repository = new FakeParametroRepository { ExistsResult = true };
        var commands = CreateCommands(parametros: repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.CreateParametroAsync(
            new ParametroWriteRequest(" Impresora ", "Generic"),
            CancellationToken.None));

        Assert.Null(repository.LastRequest);
    }

    [Fact]
    public async Task CreateParametroAsync_RejectsInvalidTimeZone()
    {
        var repository = new FakeParametroRepository();
        var commands = CreateCommands(parametros: repository);

        await Assert.ThrowsAsync<ArgumentException>(() => commands.CreateParametroAsync(
            new ParametroWriteRequest("Zona horaria", "Marte/Base"),
            CancellationToken.None));

        Assert.Null(repository.LastRequest);
    }

    [Fact]
    public async Task CreateParametroAsync_NormalizesTimeZone()
    {
        var repository = new FakeParametroRepository();
        var commands = CreateCommands(parametros: repository);

        await commands.CreateParametroAsync(
            new ParametroWriteRequest(" zona horaria ", "  America/Bogota  "),
            CancellationToken.None);

        Assert.Equal("zona horaria", repository.LastRequest?.Nombre);
        Assert.Equal("America/Bogota", repository.LastRequest?.Value);
    }

    [Fact]
    public async Task CreateUsuarioAsync_HashesPasswordAndSetsAudit()
    {
        var repository = new FakeUsuarioRepository();
        var commands = CreateCommands(usuarios: repository);

        await commands.CreateUsuarioAsync(ValidUsuario(), CancellationToken.None);

        Assert.Equal("hash-secret123", repository.LastPasswordHash);
        Assert.Equal("admin", repository.LastRequest?.UserName);
        Assert.Equal(2, repository.LastIdUserAction);
    }

    [Fact]
    public async Task CreateUsuarioAsync_RejectsShortPasswordWithoutParameterSuffix()
    {
        var commands = CreateCommands();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => commands.CreateUsuarioAsync(
            ValidUsuario() with { Password = "abc" },
            CancellationToken.None));

        Assert.Equal("La contraseña debe tener al menos 6 caracteres.", exception.Message);
    }

    [Fact]
    public async Task CreateUsuarioAsync_RejectsMissingPassword()
    {
        var commands = CreateCommands();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => commands.CreateUsuarioAsync(
            ValidUsuario() with { Password = null },
            CancellationToken.None));

        Assert.Equal("La contraseña es obligatoria.", exception.Message);
    }

    [Fact]
    public async Task UpdateUsuarioAsync_RejectsShortPasswordWithoutParameterSuffix()
    {
        var commands = CreateCommands();

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => commands.UpdateUsuarioAsync(
            3,
            ValidUsuario() with { Password = "abc" },
            CancellationToken.None));

        Assert.Equal("La contraseña debe tener al menos 6 caracteres.", exception.Message);
    }

    [Fact]
    public async Task UpdateUsuarioAsync_PreventsSelfDeactivation()
    {
        var repository = new FakeUsuarioRepository();
        var currentUser = new FakeCurrentUser { UserId = 2 };
        var commands = CreateCommands(usuarios: repository, currentUser: currentUser);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.UpdateUsuarioAsync(
            2,
            ValidUsuario() with { Active = false },
            CancellationToken.None));

        Assert.False(repository.UpdateCalled);
    }

    [Fact]
    public async Task SavePermissionsAsync_RejectsRepeatedMenus()
    {
        var session = new FakeSession();
        var commands = CreateCommands(session: session);
        var permissions = new PermissionWriteRequest(3,
        [
            new MenuPermissionWrite(1, true, false, false, false),
            new MenuPermissionWrite(1, true, false, false, false)
        ]);

        await Assert.ThrowsAsync<ArgumentException>(
            () => commands.SavePermissionsAsync(permissions, CancellationToken.None));

        Assert.False(session.BeginCalled);
    }

    [Fact]
    public async Task SavePermissionsAsync_RollsBackWhenUserDoesNotExist()
    {
        var session = new FakeSession();
        var repository = new FakePermisosRepository { UserExists = false };
        var commands = CreateCommands(permisos: repository, session: session);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.SavePermissionsAsync(
            new PermissionWriteRequest(3, [new MenuPermissionWrite(1, true, false, false, false)]),
            CancellationToken.None));

        Assert.True(session.BeginCalled);
        Assert.True(session.RollbackCalled);
        Assert.False(session.CommitCalled);
    }

    [Fact]
    public async Task CreateRoleAsync_NormalizesNameAndSetsAudit()
    {
        var repository = new FakeRoleRepository();
        var commands = CreateCommands(roles: repository);

        await commands.CreateRoleAsync(new RoleWriteRequest("  Supervisor  ", 2, true), CancellationToken.None);

        Assert.NotNull(repository.LastRequest);
        Assert.Equal("Supervisor", repository.LastRequest.Name);
        Assert.Equal(2, repository.LastRequest.IdProfile);
        Assert.Equal(2, repository.LastIdUserAction);
        Assert.Equal(NowValue, repository.LastNow);
    }

    [Fact]
    public async Task CreateRoleAsync_RejectsDuplicateName()
    {
        var repository = new FakeRoleRepository { ExistsResult = true };
        var commands = CreateCommands(roles: repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.CreateRoleAsync(
            new RoleWriteRequest("Supervisor", 2, true),
            CancellationToken.None));

        Assert.False(repository.CreateCalled);
    }

    [Fact]
    public async Task UpdateRoleAsync_PreventsDeactivatingRoleWithUsers()
    {
        var repository = new FakeRoleRepository
        {
            Role = new RoleItem(7, "Supervisor", 2, "Cajero", false, true, 1),
            CountUsersResult = 1
        };
        var commands = CreateCommands(roles: repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.UpdateRoleAsync(
            7,
            new RoleWriteRequest("Supervisor", 2, false),
            CancellationToken.None));

        Assert.False(repository.UpdateCalled);
    }

    [Fact]
    public async Task UpdateRoleAsync_PreventsRemovingLastAdministrator()
    {
        var repository = new FakeRoleRepository
        {
            Role = new RoleItem(7, "Administrador", 1, "Administrador", true, true, 1),
            CountUsersResult = 1,
            CountActiveUsersResult = 1,
            OtherAdministratorCountResult = 0
        };
        var commands = CreateCommands(roles: repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.UpdateRoleAsync(
            7,
            new RoleWriteRequest("Administrador", 2, true),
            CancellationToken.None));

        Assert.False(repository.UpdateCalled);
    }

    [Fact]
    public async Task DeleteRoleAsync_PreventsDeactivatingRoleWithUsers()
    {
        var repository = new FakeRoleRepository { CountUsersResult = 1 };
        var commands = CreateCommands(roles: repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.DeleteRoleAsync(7, CancellationToken.None));

        Assert.False(repository.DeactivateCalled);
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_RollsBackWhenRoleDoesNotExist()
    {
        var session = new FakeSession();
        var repository = new FakeRolePermissionsRepository { RoleExists = false };
        var commands = CreateCommands(rolePermissions: repository, session: session);

        await Assert.ThrowsAsync<InvalidOperationException>(() => commands.SaveRolePermissionsAsync(
            new RolePermissionWriteRequest(7, [new MenuPermissionWrite(1, true, false, false, false)]),
            CancellationToken.None));

        Assert.True(session.BeginCalled);
        Assert.True(session.RollbackCalled);
        Assert.False(session.CommitCalled);
    }

    [Fact]
    public async Task SaveRolePermissionsAsync_RejectsRepeatedMenus()
    {
        var session = new FakeSession();
        var commands = CreateCommands(session: session);

        await Assert.ThrowsAsync<ArgumentException>(() => commands.SaveRolePermissionsAsync(
            new RolePermissionWriteRequest(7,
            [
                new MenuPermissionWrite(1, true, false, false, false),
                new MenuPermissionWrite(1, true, false, false, false)
            ]),
            CancellationToken.None));

        Assert.False(session.BeginCalled);
    }

    private static ConfigurationCommands CreateCommands(
        IRangoNumeracionRepository? rangos = null,
        IParametroRepository? parametros = null,
        IUsuarioManagementRepository? usuarios = null,
        IPermisosRepository? permisos = null,
        IRoleManagementRepository? roles = null,
        IRolePermissionsRepository? rolePermissions = null,
        IDbSession? session = null,
        ICurrentUser? currentUser = null)
        => new(
            rangos ?? new FakeRangoRepository(),
            parametros ?? new FakeParametroRepository(),
            usuarios ?? new FakeUsuarioRepository(),
            permisos ?? new FakePermisosRepository(),
            roles ?? new FakeRoleRepository(),
            rolePermissions ?? new FakeRolePermissionsRepository(),
            null!,
            new FakePasswordHasher(),
            session ?? new FakeSession(),
            new FakeClock(),
            currentUser ?? new FakeCurrentUser());

    private static RangoNumeracionWriteRequest ValidRango()
        => new(
            7,
            21,
            "FV",
            1,
            999999999,
            string.Empty,
            string.Empty,
            null,
            null,
            false,
            true,
            true,
            false);

    private static UsuarioWriteRequest ValidUsuario()
        => new(
            7,
            "admin",
            "secret123",
            "Ana",
            "Pérez",
            null,
            1,
            true);

    private sealed class FakeRangoRepository : IRangoNumeracionRepository
    {
        public RangoNumeracionWriteRequest? LastRequest { get; private set; }
        public int LastIdUserAction { get; private set; }
        public DateTime LastNow { get; private set; }

        public Task<IReadOnlyList<Domain.Configuration.RangoNumeracion>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Domain.Configuration.RangoNumeracion>>([]);

        public Task<int> CreateAsync(
            RangoNumeracionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastIdUserAction = idUserAction;
            LastNow = now;
            return Task.FromResult(1);
        }

        public Task<bool> UpdateAsync(
            int id,
            RangoNumeracionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> SoftDeleteAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);
    }

    private sealed class FakeParametroRepository : IParametroRepository
    {
        public bool ExistsResult { get; init; }
        public ParametroWriteRequest? LastRequest { get; private set; }

        public Task<IReadOnlyList<Domain.Configuration.Parametro>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Domain.Configuration.Parametro>>([]);

        public Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken)
            => Task.FromResult<string?>(null);

        public Task<bool> ExistsAsync(string nombre, int? exceptId, CancellationToken cancellationToken)
            => Task.FromResult(ExistsResult);

        public Task<int> CreateAsync(ParametroWriteRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.FromResult(1);
        }

        public Task<bool> UpdateAsync(
            int id,
            ParametroWriteRequest request,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(true);
    }

    private sealed class FakeUsuarioRepository : IUsuarioManagementRepository
    {
        public UsuarioWriteRequest? LastRequest { get; private set; }
        public string? LastPasswordHash { get; private set; }
        public int LastIdUserAction { get; private set; }
        public bool UpdateCalled { get; private set; }

        public Task<IReadOnlyList<Domain.Identity.User>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Domain.Identity.User>>([]);

        public Task<int> CreateAsync(
            UsuarioWriteRequest request,
            string passwordHash,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastPasswordHash = passwordHash;
            LastIdUserAction = idUserAction;
            return Task.FromResult(3);
        }

        public Task<bool> UpdateAsync(
            int id,
            UsuarioWriteRequest request,
            string? passwordHash,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            UpdateCalled = true;
            return Task.FromResult(true);
        }

        public Task<bool> DeactivateAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);
    }

    private sealed class FakePermisosRepository : IPermisosRepository
    {
        public bool UserExists { get; init; } = true;

        public Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(int idUser, CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<MenuPermissionItem>>([]);

        public Task<bool> UserExistsAsync(int idUser, CancellationToken cancellationToken)
            => Task.FromResult(UserExists);

        public Task SaveAsync(
            PermissionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class FakeRoleRepository : IRoleManagementRepository
    {
        public bool ExistsResult { get; init; }
        public bool? ProfileAdministratorResult { get; init; } = false;
        public int CountUsersResult { get; init; }
        public int CountActiveUsersResult { get; init; }
        public int OtherAdministratorCountResult { get; init; }
        public RoleItem? Role { get; init; }
        public RoleWriteRequest? LastRequest { get; private set; }
        public int LastIdUserAction { get; private set; }
        public DateTime LastNow { get; private set; }
        public bool CreateCalled { get; private set; }
        public bool UpdateCalled { get; private set; }
        public bool DeactivateCalled { get; private set; }

        public Task<IReadOnlyList<RoleItem>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<RoleItem>>([]);

        public Task<RoleItem?> GetAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(Role);

        public Task<bool> ExistsAsync(string name, int? exceptId, CancellationToken cancellationToken)
            => Task.FromResult(ExistsResult);

        public Task<bool?> GetProfileAdministratorAsync(int idProfile, CancellationToken cancellationToken)
            => Task.FromResult(ProfileAdministratorResult);

        public Task<int> CreateAsync(
            RoleWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastIdUserAction = idUserAction;
            LastNow = now;
            CreateCalled = true;
            return Task.FromResult(1);
        }

        public Task<bool> UpdateAsync(
            int id,
            RoleWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            LastIdUserAction = idUserAction;
            LastNow = now;
            UpdateCalled = true;
            return Task.FromResult(true);
        }

        public Task<bool> DeactivateAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            DeactivateCalled = true;
            return Task.FromResult(true);
        }

        public Task<int> CountUsersAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(CountUsersResult);

        public Task<int> CountActiveUsersAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(CountActiveUsersResult);

        public Task<int> CountOtherAdministratorRolesAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(OtherAdministratorCountResult);
    }

    private sealed class FakeRolePermissionsRepository : IRolePermissionsRepository
    {
        public bool RoleExists { get; init; } = true;
        public RolePermissionWriteRequest? LastRequest { get; private set; }

        public Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(
            int idRole,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<MenuPermissionItem>>([]);

        public Task<bool> RoleExistsAsync(int idRole, CancellationToken cancellationToken)
            => Task.FromResult(RoleExists);

        public Task SaveAsync(
            RolePermissionWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.CompletedTask;
        }
    }

    private sealed class FakePasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"hash-{password}";
        public bool Verify(string encodedHash, string password) => true;
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(NowValue);

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(DateOnly.FromDateTime(NowValue));
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId { get; set; } = 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda) { }
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) { }
        public void Clear() { }
    }

    private sealed class FakeSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction => null;
        public bool HasActiveTransaction => BeginCalled && !CommitCalled && !RollbackCalled;
        public int? TenantId => 1;
        public int? IdTienda => 7;
        public bool BeginCalled { get; private set; }
        public bool CommitCalled { get; private set; }
        public bool RollbackCalled { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            BeginCalled = true;
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            CommitCalled = true;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            RollbackCalled = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
