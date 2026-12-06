# Reglas detalladas del agente CSharpQAExpert

> **Reglas globales** (stack, convenciones de test GivenWhenThen, Assert, Moq, PascalCase, proyectos, quality gate, estructura de tests, errores de dominio): `.github/copilot-instructions.md`.
> Este fichero contiene las **reglas específicas de QA** con patrones de código y ejemplos que el agente `CSharpQAExpert` usa como referencia técnica.

---

## Límite de alcance

Trabaja solo sobre los criterios y rutas afectados por la asignación. No refactorices tests no relacionados ni añadas casos para métodos que no cambiaron. Audita helpers y duplicación dentro de ese alcance; extrae un helper solo si la repetición afecta al trabajo asignado.

## 1. Helpers en clases separadas — dónde va cada cosa

| Scope | Ubicación | Ejemplo |
|-------|-----------|---------|
| Setup, mocks, costrucción compartida | Clase base genérica de la suite | `GenericAdminAddRecordingTest.BuildValidCommand()` |
| Local a la carpeta de test | Clase de instancia en el mismo directorio | `AdminAddRecordingCommandBuilder.cs` |
| Compartido entre suites del proyecto | `Helpers/` en la raíz del proyecto | `UserFakeBuilder.cs` |

```csharp
// ❌ PROHIBIDO — método helper privado inline
private AdminAddRecordingCommand BuildValidCommand() => new(...);

// ✅ OBLIGATORIO — en la clase base genérica de la suite
// GenericAdminAddRecordingTest.cs
protected AdminAddRecordingCommand BuildValidCommand() => new(
    Name: "Meditacion test", Description: "Descripcion de test",
    Type: RecordingType.Meditacion,
    FileStream: new MemoryStream(new byte[] { 1, 2, 3 }),
    FileName: "test.mp4");
```

---

## 2. `It.IsAny<T>()` prohibido en `Verify`

`It.IsAny<T>()` está **completamente prohibido** en `Verify(...)`. Usar `It.Is<T>(predicate)` con los valores reales.

```csharp
// ❌ PROHIBIDO
RegistryPortMock.Verify(
    x => x.SaveAsync(It.IsAny<RecordingEntity>(), It.IsAny<CancellationToken>()),
    Times.Once);

// ✅ OBLIGATORIO
RegistryPortMock.Verify(
    x => x.SaveAsync(
        It.Is<RecordingEntity>(e =>
            e.Name == command.Name &&
            e.StorageKey == expectedStorageKey &&
            !string.IsNullOrEmpty(e.Id)),
        It.Is<CancellationToken>(ct => ct == CancellationToken.None)),
    Times.Once,
    "SaveAsync debe llamarse una vez con la entidad correcta");
```

---

## 3. Patrones de helpers

### Entity builder con Bogus
```csharp
public sealed class UserBuilder
{
    private readonly Faker _faker = new();

    public User Valid() => User.Create(Guid.NewGuid(), _faker.Internet.Email(), _faker.Name.FullName());
    public User WithEmail(string email) => User.Create(Guid.NewGuid(), email, _faker.Name.FullName());
}
```

### Mock factory centralizada
```csharp
public sealed class UserRepositoryMockFactory
{
    public Mock<IUserRepository> Empty()
    {
        Mock<IUserRepository> mock = new();
        mock.Setup(r => r.GetByIdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((User?)null);
        return mock;
    }

    public Mock<IUserRepository> WithUser(User user)
    {
        Mock<IUserRepository> mock = new();
        mock.Setup(r => r.GetByIdAsync(user.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(user);
        return mock;
    }
}
```

---

## 4. Helpers heredados — no duplicar lógica existente

Antes de crear un helper, comprobar si ya existe en las clases base del proyecto.

### Web.AcceptanceTests — `GenericAcceptanceTest<TApp>` ya proporciona

| Método | Descripción |
|--------|-------------|
| `RegisterUser(username, email, password)` | Registra un usuario |
| `RegisterAndConfirmUser(username, email, password)` | Registra y confirma un usuario |
| `RegisterAndConfirmAdmin(username, email, password)` | Registra, confirma y promueve a admin |
| `AuthenticateUser(email, password)` | Autentica y devuelve `AuthenticationResult` |
| `WaitForVerificationCode(itemId, timeout)` | Espera código de verificación en DynamoDB |
| `CheckForUser(userId)` | Recupera un usuario del repositorio |
| `GetObjectFromFactory<T>()` | Resuelve un servicio del DI container |
| `CreateValidMultipartForm(templateName, fileName, content)` | Construye un formulario multipart genérico |

```csharp
// ❌ PROHIBIDO — envolver métodos que ya existen
public async Task AuthenticateAsAdmin<TApp>(GenericAcceptanceTest<TApp> test) { ... }

// ✅ OBLIGATORIO — usar directamente los métodos heredados
string email = TheFaker.Internet.Email();
await RegisterAndConfirmAdmin(TheFaker.Person.FullName, email, ThePassword);
AuthenticationResult auth = await AuthenticateUser(email, ThePassword);
Client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", auth.AccessToken);
```

### Infrastructure.IntegrationTests — `TestBase` ya proporciona

| Método | Descripción |
|--------|-------------|
| `CreateDynamoDBContext()` | Crea un `IDynamoDBContext` con perfil AWS |
| `CreateTestLogger<T>()` | Crea un `ILogger<T>` para tests |
| `CreateTestConfiguration()` | Crea configuración desde `appsettings.Test.json` |
| `CreateValidUser()` | Crea una `UserEntity` válida con Bogus |
| `CleanupUser(userId, context)` | Elimina un usuario de DynamoDB |

Los helpers específicos de cada feature (ej: `CreateValidRecordingEntity`, `CleanupRecording`) se colocan en la clase base genérica de la suite (ej: `GenericRecordingRepositoryTest`).

---

## 5. Checklist de revisión por ticket

### Reglas generales de implementación
- [ ] Sin métodos `static`
- [ ] Una clase por fichero
- [ ] Se inspeccionaron y reutilizaron clases/abstracciones antes de crear duplicados
- [ ] Si integrar en una clase existente evita duplicación, se consultó al `ProductOwner` antes de implementarlo
- [ ] Las clases y métodos nuevos/modificados incluyen comentarios explicativos útiles; la lógica no obvia está aclarada sin comentarios redundantes

### Tests unitarios / funcionales
- [ ] Cada clase bajo test tiene su carpeta con clase base genérica (§10 `copilot-instructions`)
- [ ] Cada método público tiene su propio fichero de test
- [ ] La clase base genérica extiende `TestBase` / `GenericAcceptanceTest<TApp>` si existe en el proyecto
- [ ] Sin tests para clases `[Mapper]` Mapperly
- [ ] Mocks en factories o clase base; no `new Mock<>()` inline en cada test
- [ ] Sin construcción de objetos inline; en builders o clase base genérica
- [ ] Sin `var`; tipos explícitos
- [ ] `// Given`, `// When`, `// Then` — nunca Arrange/Act/Assert
- [ ] `Assert.That(actual, constraint, "mensaje con valores reales")`
- [ ] `Verify` con `It.Is<T>` exacto y `Times` explícito; nunca `It.IsAny` en Verify
- [ ] `VerifyNoOtherCalls()` al final de cada test con mocks
- [ ] PascalCase en campos de instancia de clases de test
- [ ] Los casos de validación de datos están en tests del `Validator` y no duplicados en tests de `CommandHandler`/`QueryHandler`
- [ ] Existe cobertura de aceptación para rechazos por datos inválidos en endpoints/casos de uso que validan entrada
- [ ] Formato validado con `dotnet format --verify-no-changes` antes del quality gate

### Tests de integración (Infrastructure.IntegrationTests) — OBLIGATORIOS si se tocó Infrastructure
- [ ] Existe al menos un fichero de test por cada método público del repositorio/servicio afectado
- [ ] Camino feliz cubierto (operación correcta devuelve `Result.Success`)
- [ ] Camino de no encontrado / resultado vacío cubierto → error de dominio mapeado correcto (ej. `RecordingErrors.NotFound`)
- [ ] Camino de error genérico cubierto → `GenericPersistenceErrors.GeneralError` (`GPE-999`) cuando no hay mapeo específico
- [ ] Los caminos aplicables están cubiertos para los métodos afectados, sin ampliar tests a métodos ajenos al cambio
- [ ] La clase base genérica extiende `TestBase` del proyecto
- [ ] Los tests limpian su estado al finalizar (`[TearDown]`)
- [ ] No se testean clases `GenericDynamoRepository` ni `GenericS3Repository` directamente; se testea el adapter concreto

### Tests de aceptación (Web.AcceptanceTests) — OBLIGATORIOS si se tocó Web o Application
- [ ] Helpers de `GenericAcceptanceTest<TApp>` usados sin duplicación
- [ ] Los tests limpian su estado al finalizar (`[TearDown]`)

### Calidad general
- [ ] Sin setup duplicado en más de 2 tests (extraer a clase base)
- [ ] Sin `Thread.Sleep()` ni delays hardcodeados
- [ ] Sin `.Result` o `.Wait()`
- [ ] Todo camino del código productivo cambiado cubierto por al menos un test
