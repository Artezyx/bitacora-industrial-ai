using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

public partial class HomeController {
    public async Task<IActionResult> Index(Phase? state) {
        var query=db.Cases.AsQueryable();
        if(state.HasValue) query=query.Where(x=>x.State==state);
        return View(new Desk(await db.Guides.ToListAsync(),await query.OrderByDescending(x=>x.Id).ToListAsync()));
    }

    [HttpGet("/api/cases")]
    public async Task<IActionResult> Cases() => Ok(await db.Cases.OrderByDescending(c=>c.Id)
        .Select(c=>new {c.Id,c.Created,c.Area,State=c.State.ToString(),c.Delivered}).Take(100).ToListAsync());

    [Authorize(Roles="Supervisor"),HttpPost]
    public async Task<IActionResult> Publish(string title,string area,string body) {
        if(!Valid(title,90)||!Valid(area,45)||!Valid(body,1600)||body.Trim().Length<25)
            return Flash("Revisa los campos del procedimiento.");
        db.Guides.Add(new Guide{Title=title.Trim(),Area=area.Trim(),Body=body.Trim()});
        return await Commit($"Procedimiento publicado · {title}");
    }
    static bool Valid(string? value,int max) => !string.IsNullOrWhiteSpace(value) && value.Length<=max;

    [Authorize(Roles="Operador"),HttpPost,Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("access")]
    public async Task<IActionResult> Ask(string question,CancellationToken ct) {
        if(!Valid(question,400)) return Flash("Escribe hasta 400 caracteres.");
        var hits=Retrieval.Find(question,await db.Guides.AsNoTracking().ToListAsync(ct));
        var selected=hits.FirstOrDefault();
        var method="Sin coincidencias";
        var answer="No encontré un procedimiento suficiente. Solicita revisión de soporte.";
        if(selected!=null) {
            method="Búsqueda local";
            answer=selected.Body;
            var output=await gateway.Ask(
                "Selecciona el procedimiento pertinente. Devuelve solo JSON con id entero y cita textual continua de al menos 30 caracteres que responda la consulta. Usa id 0 si falta evidencia.",
                new {question,procedimientos=hits.Select(g=>new {id=g.Id,titulo=g.Title,texto=g.Body})},ct);
            if(output!=null) {
                try {
                    using var doc=JsonDocument.Parse(output);
                    var root=doc.RootElement;
                    var id=root.GetProperty("id").GetInt32();
                    if(id==0) {
                        selected=null;
                        answer="La consulta requiere revisión de soporte.";
                        method="IA · sin evidencia suficiente";
                    } else {
                        var source=hits.FirstOrDefault(g=>g.Id==id);
                        var quote=root.GetProperty("cita").GetString();
                        if(source!=null && quote?.Length>=30 && source.Body.Contains(quote,StringComparison.Ordinal)) {
                            selected=source;
                            answer=quote;
                            method="IA · cita verificada";
                        }
                    }
                } catch(Exception e) when(e is JsonException or InvalidOperationException or KeyNotFoundException or FormatException) {
                    // La respuesta local permanece si el proveedor incumple el formato.
                }
            }
        }
        db.Cases.Add(new Case{Question=question,Answer=answer,Method=method,Area=selected?.Area??"Mesa de ayuda",
            Sources=selected==null ? null : $"Documento {selected.Id} · {selected.Title}"});
        return await Commit($"Consulta registrada · {method}");
    }

    [Authorize(Roles="Operador"),HttpPost]
    public async Task<IActionResult> Open(int id) {
        var c=await db.Cases.FindAsync(id);
        if(c?.State!=Phase.Consulta) return Flash("Consulta no disponible.");
        c.State=Phase.Abierta;
        return await Commit($"Incidencia {id} · Abierta en {c.Area}");
    }
    [Authorize(Roles="Supervisor"),HttpPost]
    public async Task<IActionResult> Assign(int id) {
        var c=await db.Cases.FindAsync(id);
        if(c?.State!=Phase.Abierta) return Flash("La incidencia debe estar abierta.");
        c.State=Phase.Asignada;
        return await Commit($"Incidencia {id} · Asignada a {c.Area}");
    }
    [Authorize(Roles="Supervisor"),HttpPost]
    public async Task<IActionResult> Notify(int id,CancellationToken ct) {
        var c=await db.Cases.FindAsync(id);
        if(c?.State!=Phase.Asignada || c.Delivered) return Flash("Notificación no disponible.");
        if(!await gateway.Deliver(c.Reference.ToString(),new {
            type="case.assigned",c.Reference,c.Area,c.Question,c.Sources},ct))
            return Flash("Sin confirmación del conector. Puedes reintentar.");
        c.Delivered=true;
        return await Commit($"Incidencia {id} · Aviso aceptado por el conector");
    }
    [Authorize(Roles="Supervisor"),HttpPost]
    public async Task<IActionResult> Close(int id,string resolution) {
        var c=await db.Cases.FindAsync(id);
        if(c?.State!=Phase.Asignada || !Valid(resolution,400)) return Flash("Revisa estado y resolución.");
        c.State=Phase.Cerrada;
        c.Resolution=resolution;
        return await Commit($"Incidencia {id} · Cerrada");
    }
}
