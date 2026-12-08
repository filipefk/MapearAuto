## Visão geral

MapearAuto é uma biblioteca de mapeamento entidade ↔ DTO, sem dependências externas, criada para substituir o AutoMapper em alguns projetos. A API pública usa os mesmos nomes do subconjunto do AutoMapper usado nesses projetos (`Profile`, `CreateMap`, `ForMember`, `MapFrom`, `Ignore`, `ConvertUsing`, `ConstructUsing`, `BeforeMap`/`AfterMap`, `MapperConfiguration`, `IMapper`, `AssertConfigurationIsValid`) para que a migração seja só trocar `using AutoMapper;` por `using MapearAuto;`. Ao alterar comportamento, mantenha a compatibilidade de nomes e de semântica com o AutoMapper. O README lista os recursos suportados e os não suportados (`ReverseMap`, `ProjectTo`, `ITypeConverter`/`IValueResolver`, `Condition`, `ForPath`, `Include`, mapeamento por construtor).

- Biblioteca: `net10.0` e `net8.0` (os consumidores ainda estão em .NET 8, então não use APIs exclusivas do .NET 10).
- Testes: xUnit, `net10.0`. `InternalsVisibleTo` expõe os tipos `Internal` ao projeto de testes.
- Solução no formato `.slnx`. Mensagens de exceção e nomes de teste/modelos estão em português.

## Comandos

```powershell
dotnet build MapearAuto.slnx
dotnet test MapearAuto.slnx
dotnet test tests/MapearAuto.Tests --filter "FullyQualifiedName~MapperTests.NomeDoTeste"
dotnet pack src/MapearAuto -c Release
```

## Arquitetura

Fluxo: `Profile.CreateMap` → `MappingExpression` (definição) → `TypeMap` (imutável) → `Mapper.MapCore` (execução por reflexão).

- **Configuração** (`MapperConfiguration.cs`): o construtor executa o delegate de configuração, coleta os perfis (um `DefaultProfile` interno recebe os `cfg.CreateMap` diretos) e chama `Build()` em cada `ITypeMapDefinition`, guardando os `TypeMap` por `TypePair`. Em caso de pares duplicados, vale o último registrado. `FindTypeMap` resolve e cacheia (`ConcurrentDictionary`) procurando pelo tipo de origem, depois pelos tipos base (proxies usam o mapa da base) e depois pelas interfaces. A configuração é imutável e thread-safe; o README recomenda registrar o mapper como singleton.
- **Definição** (`Internal/MappingExpression.cs`): `Build()` percorre as propriedades graváveis do destino; para cada uma usa o `ForMember` configurado ou procura na origem por convenção de nome (case-insensitive, com flattening `CidadeNome` ← `Cidade.Nome`, via `TypeHelper.FindSourceMemberChain`). Membros sem correspondência vão para `UnmappedMembers`, que só são verificados em `AssertConfigurationIsValid`. `MapFrom` compila a expressão de forma lazy e converte `NullReferenceException`/`ArgumentNullException` em valor padrão (comportamento do AutoMapper). Com `ConvertUsing`, nenhum membro é mapeado.
- **Execução** (`Mapper.cs`): `MapCore` é recursivo — para cada valor tenta, nessa ordem: `TypeMap` registrado → coleção (`MapCollection`) → `TypeConversion.TryConvert` → exceção. Origem nula vira `null`/default e coleção nula vira coleção vazia (`MapNull`). Para propriedades de referência do destino com getter público (`MemberMap.UseDestinationValue`), o valor atual do destino é reaproveitado (coleções existentes são limpas e repreenchidas). Exceções inesperadas são envolvidas em `MapearAutoException` com o nome do membro/mapa.
- **Auxiliares** (`Internal/`): `TypeHelper` cuida de reflexão com caches (membros legíveis, tipo de elemento, `CollectionAccessor` para `Add`/`Clear` de coleções genéricas, criação de `List`/`HashSet`/arrays a partir de interfaces); `TypeConversion` faz as conversões implícitas (enum ↔ string, string → `Guid`/`DateOnly`/`TimeOnly`, `Nullable`, `IConvertible`, qualquer tipo → `string`) e `CanMap`, usado na validação.
- **Exceções** (`Exceptions.cs`): `MapearAutoException` em tempo de mapeamento; `MapearAutoConfigurationException` (subclasse) para erros de configuração/validação.

Os testes (`tests/MapearAuto.Tests`) usam um perfil `PerfilDeTeste` com modelos em `Modelos.cs` que reproduzem cenários reais dos projetos consumidores; novos cenários de compatibilidade com o AutoMapper devem seguir esse padrão.
