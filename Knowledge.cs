using System.ComponentModel.DataAnnotations;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

public class Guide {
    public int Id {get;set;}
    public required string Title {get;set;}
    public required string Body {get;set;}
    public required string Area {get;set;}
}
public enum Phase { Consulta, Abierta, Asignada, Cerrada }
public class Case {
    public int Id {get;set;}
    public Guid Reference {get;set;}=Guid.NewGuid();
    public DateTime Created {get;set;}=DateTime.UtcNow;
    public required string Question {get;set;}
    public required string Answer {get;set;}
    public required string Area {get;set;}
    public required string Method {get;set;}
    public string? Sources {get;set;}
    [ConcurrencyCheck] public Phase State {get;set;}
    public string? Resolution {get;set;}
    [ConcurrencyCheck] public bool Delivered {get;set;}
}
public class Store(DbContextOptions<Store> options):DbContext(options) {
    public DbSet<Guide> Guides => Set<Guide>();
    public DbSet<Case> Cases => Set<Case>();
    public DbSet<Audit> Events => Set<Audit>();
    public async Task Seed() {
        if(await Guides.AnyAsync()) return;
        Guides.AddRange(
        new Guide{Title="ET-04 · Etiqueta ilegible",Area="Calidad",Body="Para una etiqueta ilegible, registra el lote y la orden en el módulo de calidad. Solicita validación antes de reimprimir. Adjunta el folio de la reimpresión al expediente."},
        new Guide{Title="RC-12 · Diferencia de inventario",Area="Almacén",Body="Ante una diferencia de inventario registra el saldo teórico y el conteo físico. Pide un segundo conteo al responsable de turno y documenta el motivo del ajuste."},
        new Guide{Title="TI-03 · Pedido duplicado en ERP",Area="Sistemas",Body="Si el ERP muestra un pedido duplicado, conserva ambos folios y el identificador externo. Abre un incidente de conciliación antes de volver a enviar el pedido."},
        new Guide{Title="DV-20 · Devolución de material",Area="Logística",Body="Para registrar una devolución de material captura el número de remisión, lote y cantidad. Vincula el dictamen de calidad antes de solicitar la nota de crédito."});
        await SaveChangesAsync();
    }
}
public record Desk(List<Guide> Guides,List<Case> Cases);

public static class Retrieval {
    static readonly HashSet<string> Ignore = new("para como que una con por del los las hay puedo debo hacer tengo cuando donde cual sobre esta sin ante registra registrar".Split());
    static HashSet<string> Tokens(string text) {
        var clean=string.Concat(text.ToLowerInvariant().Normalize(NormalizationForm.FormD)
            .Where(c=>CharUnicodeInfo.GetUnicodeCategory(c)!=UnicodeCategory.NonSpacingMark));
        return Regex.Matches(clean,@"[a-z0-9]{3,}").Select(m=>m.Value)
            .Where(t=>!Ignore.Contains(t)).ToHashSet();
    }
    public static List<Guide> Find(string q,List<Guide> guides) {
        var terms=Tokens(q);
        return guides.Select(g=>{
            var title=Tokens(g.Title);
            var body=Tokens(g.Body);
            var score=terms.Sum(t=>title.Contains(t)?3:body.Contains(t)?1:0);
            return (g,score);
        }).Where(p=>p.score>=3).OrderByDescending(p=>p.score).ThenBy(p=>p.g.Id)
          .Take(3).Select(p=>p.g).ToList();
    }
}
