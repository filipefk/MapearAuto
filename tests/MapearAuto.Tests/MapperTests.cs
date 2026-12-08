namespace MapearAuto.Tests;

public class PerfilDeTeste : Profile
{
    public PerfilDeTeste()
    {
        CreateMap<RequestCadastrarUsuario, Usuario>()
            .ForMember(dest => dest.Organizacao, opt => opt.Ignore())
            .ForMember(dest => dest.PerfisAcesso, opt => opt.Ignore());

        CreateMap<Usuario, ResponseDadosUsuario>()
            .ForMember(dest => dest.Status, opt => opt.MapFrom(src => src.Status.ToString()))
            .ForMember(dest => dest.Organizacao, opt => opt.MapFrom(src => src.Organizacao.Nome))
            .ForMember(dest => dest.PerfisAcesso, opt => opt.MapFrom(src => src.PerfisAcesso.Select(perfil => perfil.Nome)))
            .ForMember(dest => dest.DataNascimento, opt => opt.MapFrom(src => src.DataNascimento != null ? src.DataNascimento.Value.ToString("dd/MM/yyyy") : null));

        CreateMap<Usuario, ResponseDadosBasicosUsuario>();

        CreateMap<Cartorio, ResponseCartorioCompleto>();
        CreateMap<Arrecadacao, ResponseArrecadacaoCartorio>();
        CreateMap<UnidadeInterligada, ResponseUnidadeInterligadaCartorio>()
            .ConvertUsing(src => new ResponseUnidadeInterligadaCartorio { Denominacao = "Convertido:" + src.DadosJson });
    }
}

public class MapperTests
{
    private static IMapper CriarMapper()
        => new MapperConfiguration(options => { options.AddProfile(new PerfilDeTeste()); }).CreateMapper();

    private static Usuario CriarUsuario() => new()
    {
        Nome = "Fulano",
        Email = "fulano@teste.com",
        Status = StatusUsuario.Ativo,
        Organizacao = new Organizacao { Nome = "Org", Cidade = new Cidade { Nome = "Curitiba" } },
        PerfisAcesso = [new PerfilAcesso { Nome = "Administrador" }, new PerfilAcesso { Nome = "Operador" }],
        DataNascimento = new DateOnly(1990, 5, 20),
    };

    [Fact]
    public void Mapeia_por_convencao_e_MapFrom()
    {
        var usuario = CriarUsuario();

        var response = CriarMapper().Map<ResponseDadosUsuario>(usuario);

        Assert.Equal(usuario.Id, response.Id);
        Assert.Equal("Fulano", response.Nome);
        Assert.Equal("fulano@teste.com", response.Email);
        Assert.Equal("Ativo", response.Status);
        Assert.Equal("Org", response.Organizacao);
        Assert.Equal(new[] { "Administrador", "Operador" }, response.PerfisAcesso);
        Assert.Equal("20/05/1990", response.DataNascimento);
    }

    [Fact]
    public void MapFrom_com_navegacao_nula_retorna_valor_padrao()
    {
        var usuario = CriarUsuario();
        usuario.Organizacao = null!;
        usuario.PerfisAcesso = null!;
        usuario.DataNascimento = null;

        var response = CriarMapper().Map<ResponseDadosUsuario>(usuario);

        Assert.Null(response.Organizacao);
        Assert.NotNull(response.PerfisAcesso);
        Assert.Empty(response.PerfisAcesso);
        Assert.Null(response.DataNascimento);
    }

    [Fact]
    public void Mapeia_request_para_entidade_ignorando_membros_e_convertendo_string_para_enum()
    {
        var request = new RequestCadastrarUsuario
        {
            Nome = "Beltrano",
            Email = "beltrano@teste.com",
            Status = "inativo",
            Organizacao = "Qualquer",
            PerfisAcesso = ["Admin"],
        };

        var usuario = CriarMapper().Map<Usuario>(request);

        Assert.Equal("Beltrano", usuario.Nome);
        Assert.Equal(StatusUsuario.Inativo, usuario.Status);
        Assert.Null(usuario.Organizacao);
        Assert.Empty(usuario.PerfisAcesso);
        Assert.NotEqual(Guid.Empty, usuario.Id);
    }

    [Fact]
    public void Status_vazio_resulta_no_valor_padrao_do_enum()
    {
        var usuario = CriarMapper().Map<Usuario>(new RequestCadastrarUsuario { Status = "" });

        Assert.Equal(StatusUsuario.Indefinido, usuario.Status);
    }

    [Fact]
    public void Map_para_destino_existente_atualiza_e_preserva_membros_ignorados()
    {
        var usuario = CriarUsuario();
        var idOriginal = usuario.Id;
        var organizacaoOriginal = usuario.Organizacao;

        CriarMapper().Map(new RequestCadastrarUsuario { Nome = "Novo Nome", Email = "novo@teste.com", Status = "Inativo" }, usuario);

        Assert.Equal(idOriginal, usuario.Id);
        Assert.Same(organizacaoOriginal, usuario.Organizacao);
        Assert.Equal(2, usuario.PerfisAcesso.Count);
        Assert.Equal("Novo Nome", usuario.Nome);
        Assert.Equal("novo@teste.com", usuario.Email);
        Assert.Equal(StatusUsuario.Inativo, usuario.Status);
    }

    [Fact]
    public void Mapeia_listas_de_entidades()
    {
        var usuarios = new List<Usuario> { CriarUsuario(), CriarUsuario() };

        var responses = CriarMapper().Map<List<ResponseDadosUsuario>>(usuarios.ToList());

        Assert.Equal(2, responses.Count);
        Assert.All(responses, response => Assert.Equal("Fulano", response.Nome));
    }

    [Fact]
    public void Mapeia_lista_nula_como_lista_vazia_e_objeto_nulo_como_nulo()
    {
        var mapper = CriarMapper();

        Assert.Empty(mapper.Map<List<ResponseDadosUsuario>>(null));
        Assert.Null(mapper.Map<ResponseDadosUsuario>(null));
    }

    [Fact]
    public void Mapeia_colecoes_aninhadas_e_ConvertUsing()
    {
        var cartorio = new Cartorio
        {
            Cns = "12345",
            UltimoValorArrecadado = 10.5m,
            Arrecadacoes = [new Arrecadacao { PeriodoDe = new DateOnly(2024, 1, 1), ValorArrecadado = 99m }],
            UnidadesInterligadas = [new UnidadeInterligada { DadosJson = "{}" }],
        };
        cartorio.Arrecadacoes.First().Cartorio = cartorio;

        var response = CriarMapper().Map<ResponseCartorioCompleto>(cartorio);

        Assert.Equal("12345", response.Cns);
        Assert.Equal(10.5m, response.UltimoValorArrecadado);
        var arrecadacao = Assert.Single(response.Arrecadacoes);
        Assert.Equal(new DateOnly(2024, 1, 1), arrecadacao.PeriodoDe);
        Assert.Equal(99m, arrecadacao.ValorArrecadado);
        Assert.Equal("Convertido:{}", Assert.Single(response.UnidadesInterligadas).Denominacao);
        Assert.Empty(response.OutrosDados);
    }

    [Fact]
    public void Flattening_por_nome_composto()
    {
        var response = CriarMapper().Map<ResponseDadosBasicosUsuario>(CriarUsuario());

        Assert.Equal("Org", response.OrganizacaoNome);
        Assert.Equal("Curitiba", response.OrganizacaoCidadeNome);
    }

    [Fact]
    public void Usa_mapa_do_tipo_base_para_proxies()
    {
        var proxy = new UsuarioProxy { Nome = "Proxy", Organizacao = new Organizacao { Nome = "Org" } };

        var response = CriarMapper().Map<ResponseDadosUsuario>(proxy);

        Assert.Equal("Proxy", response.Nome);
        Assert.Equal("Org", response.Organizacao);
    }

    [Fact]
    public void Map_sem_configuracao_lanca_excecao()
    {
        var exception = Assert.Throws<MapearAutoException>(() => CriarMapper().Map<ResponseDadosUsuario>(new Cartorio()));

        Assert.Contains("Mapeamento não configurado", exception.Message);
    }

    [Fact]
    public void AssertConfigurationIsValid_aponta_membros_nao_mapeados()
    {
        var configuration = new MapperConfiguration(options => options.AddProfile<PerfilDeTeste>());

        var exception = Assert.Throws<MapearAutoConfigurationException>(configuration.AssertConfigurationIsValid);

        Assert.Contains("OutrosDados", exception.Message);
        Assert.Contains("DataCriacaoUtc", exception.Message);
    }

    [Fact]
    public void AssertConfigurationIsValid_passa_quando_tudo_esta_mapeado()
    {
        var configuration = new MapperConfiguration(options =>
        {
            options.CreateMap<Arrecadacao, ResponseArrecadacaoCartorio>();
            options.CreateMap<Usuario, ResponseDadosBasicosUsuario>();
        });

        configuration.AssertConfigurationIsValid();
    }

    [Fact]
    public void AfterMap_e_ConstructUsing_sao_executados()
    {
        var mapper = new MapperConfiguration(options =>
        {
            options.CreateMap<Usuario, ResponseDadosBasicosUsuario>()
                .ConstructUsing(src => new ResponseDadosBasicosUsuario { Nome = "construido" })
                .ForMember(dest => dest.Nome, opt => opt.Ignore())
                .AfterMap((src, dest) => dest.OrganizacaoNome = "after");
        }).CreateMapper();

        var response = mapper.Map<ResponseDadosBasicosUsuario>(CriarUsuario());

        Assert.Equal("construido", response.Nome);
        Assert.Equal("after", response.OrganizacaoNome);
    }

    [Fact]
    public void ForMember_com_expressao_invalida_lanca_excecao()
    {
        Assert.Throws<ArgumentException>(() => new MapperConfiguration(options =>
            options.CreateMap<Usuario, ResponseDadosBasicosUsuario>()
                .ForMember(dest => dest.Nome.Length, opt => opt.Ignore())));
    }
}
