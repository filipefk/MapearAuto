namespace MapearAuto.Tests;

public enum StatusUsuario
{
    Indefinido,
    Ativo,
    Inativo,
}

public class EntityBase
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime DataCriacaoUtc { get; set; } = DateTime.UtcNow;
}

public class Organizacao : EntityBase
{
    public string Nome { get; set; } = string.Empty;
    public Cidade? Cidade { get; set; }
}

public class Cidade
{
    public string Nome { get; set; } = string.Empty;
}

public class PerfilAcesso : EntityBase
{
    public string Nome { get; set; } = string.Empty;
}

public class Usuario : EntityBase
{
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Senha { get; set; }
    public StatusUsuario Status { get; set; } = StatusUsuario.Indefinido;
    public ICollection<PerfilAcesso> PerfisAcesso { get; set; } = [];
    public Guid IdOrganizacao { get; set; }
    public Organizacao Organizacao { get; set; } = default!;
    public DateOnly? DataNascimento { get; set; }
}

public class UsuarioProxy : Usuario
{
}

public class RequestCadastrarUsuario
{
    public string? Nome { get; set; }
    public string? Email { get; set; }
    public string? Senha { get; set; }
    public string? Status { get; set; }
    public string? Organizacao { get; set; }
    public IList<string>? PerfisAcesso { get; set; }
}

public class ResponseDadosUsuario
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string Organizacao { get; set; } = string.Empty;
    public IList<string> PerfisAcesso { get; set; } = [];
    public string? DataNascimento { get; set; }
}

public class ResponseDadosBasicosUsuario
{
    public Guid Id { get; set; }
    public string Nome { get; set; } = string.Empty;
    public string? OrganizacaoNome { get; set; }
    public string? OrganizacaoCidadeNome { get; set; }
}

public class Cartorio : EntityBase
{
    public string Cns { get; set; } = string.Empty;
    public decimal? UltimoValorArrecadado { get; set; }
    public ICollection<Arrecadacao> Arrecadacoes { get; set; } = [];
    public ICollection<UnidadeInterligada> UnidadesInterligadas { get; set; } = [];
}

public class Arrecadacao : EntityBase
{
    public DateOnly? PeriodoDe { get; set; }
    public decimal? ValorArrecadado { get; set; }
    public Cartorio Cartorio { get; set; } = default!;
}

public class UnidadeInterligada : EntityBase
{
    public string DadosJson { get; set; } = string.Empty;
}

public class ResponseCartorioCompleto
{
    public Guid Id { get; set; }
    public string Cns { get; set; } = string.Empty;
    public decimal? UltimoValorArrecadado { get; set; }
    public IList<ResponseArrecadacaoCartorio> Arrecadacoes { get; set; } = [];
    public IList<ResponseUnidadeInterligadaCartorio> UnidadesInterligadas { get; set; } = [];
    public List<string> OutrosDados { get; set; } = [];
}

public class ResponseArrecadacaoCartorio
{
    public DateOnly? PeriodoDe { get; set; }
    public decimal? ValorArrecadado { get; set; }
}

public class ResponseUnidadeInterligadaCartorio
{
    public string? Denominacao { get; set; }
}
