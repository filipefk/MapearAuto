# MapearAuto

Biblioteca simples de mapeamento entre entidades e DTOs. A API reproduz o subconjunto mais usado do AutoMapper, então migrar costuma ser só trocar o `using`.

Alvos: `net10.0` e `net8.0`. Não depende de nenhum pacote externo.

## Instalação

```shell
dotnet add package MapearAuto
```

## Recursos suportados

| Recurso | Exemplo |
|---|---|
| Perfis | `class AutoMapping : Profile { ... CreateMap<A, B>(); }` |
| Configuração | `new MapperConfiguration(o => o.AddProfile(new AutoMapping())).CreateMapper()` |
| Também | `AddProfile<T>()`, `AddProfile(Type)`, `AddMaps(assembly)`, `cfg.CreateMap<A, B>()` |
| Convenção por nome | Sem diferenciar maiúsculas e minúsculas, incluindo propriedades herdadas |
| Flattening | `CidadeNome` ← `Cidade.Nome` |
| Ignorar membro | `.ForMember(d => d.X, o => o.Ignore())` |
| Expressão | `.ForMember(d => d.X, o => o.MapFrom(s => ...))`. Quando a expressão encontra uma referência nula, o resultado é o valor padrão, como no AutoMapper |
| Conversão total | `.ConvertUsing(s => ...)` / `.ConvertUsing((s, d) => ...)` |
| Construção / ganchos | `.ConstructUsing(...)`, `.BeforeMap(...)`, `.AfterMap(...)` |
| Novo objeto | `mapper.Map<Destino>(origem)` |
| Destino existente | `mapper.Map(origem, destino)` |
| Coleções | `mapper.Map<List<Dto>>(lista)` e coleções aninhadas (`ICollection<E>` → `IList<Dto>`, arrays e `HashSet`) |
| Conversões | enum ↔ string, string → `Guid`/`DateOnly`/`TimeOnly`, tipos `Nullable`, `IConvertible`, qualquer tipo → `string` |
| Validação | `configuration.AssertConfigurationIsValid()` |

Comportamentos iguais aos do AutoMapper:

- origem nula vira `null` e coleção nula vira coleção vazia;
- uma string vazia mapeada para um enum dá o valor padrão do enum;
- proxies (subclasses) usam o mapa do tipo base.

Não suportados: `ReverseMap`, `ProjectTo`, `ITypeConverter`/`IValueResolver`, `Condition`, `ForPath`, `Include`/herança de mapas e mapeamento por construtor.

## Migração de um projeto

1. Nos `.csproj` que usam o AutoMapper, troque `<PackageReference Include="AutoMapper" ... />` por `<PackageReference Include="MapearAuto" ... />`.
2. Troque `using AutoMapper;` por `using MapearAuto;` em todos os arquivos.
3. Recomendado: registre o mapper como **singleton** em vez de `AddScoped`. A configuração é imutável e thread-safe, e com `AddScoped` ela é refeita a cada requisição:

   ```csharp
   services.AddSingleton(new MapperConfiguration(options => options.AddProfile(new AutoMapping())).CreateMapper());
   ```
