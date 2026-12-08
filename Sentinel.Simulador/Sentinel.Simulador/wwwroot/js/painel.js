const CENARIOS = ["Normal", "Alerta", "Critico", "Aleatorio"];
const ROTULOS = { Normal: "Normal", Alerta: "Alerta", Critico: "Crítico", SemDados: "Sem dados", Aleatorio: "Aleatório" };

function token() {
    return document.querySelector('input[name="__RequestVerificationToken"]').value;
}

async function post(handler, dados = {}) {
    const corpo = new URLSearchParams(dados);
    await fetch(`?handler=${handler}`, {
        method: "POST",
        headers: { "RequestVerificationToken": token() },
        body: corpo
    });
    atualizar();
}

function comando(nome) { return post(nome); }

function configurar() {
    return post("Configurar", {
        quantidade: document.getElementById("quantidade").value,
        intervaloSegundos: document.getElementById("intervalo").value
    });
}

function rajada() {
    return post("Rajada", { grupos: document.getElementById("grupos").value });
}

function mudarCenario(id, cenario) { return post("Cenario", { idMaquina: id, cenario }); }

function enviarAgora(id) {
    const cenario = document.querySelector(`#m-${id} select`).value;
    return post("EnviarAgora", { idMaquina: id, cenario });
}

function hora(iso) {
    return iso ? new Date(iso).toLocaleTimeString("pt-BR") : "—";
}

function num(v, casas = 1) {
    return v === null || v === undefined ? "—" : Number(v).toFixed(casas);
}

function cardMaquina(m) {
    let card = document.getElementById(`m-${m.id}`);
    if (!card) {
        card = document.createElement("div");
        card.id = `m-${m.id}`;
        card.innerHTML = `
            <div class="cabeca"><strong>${m.id}</strong><span class="selo"></span></div>
            <div class="valores">
                <div><span>Temperatura</span><b class="v-temp">—</b></div>
                <div><span>Fluido (%)</span><b class="v-fluido">—</b></div>
                <div><span>Rotação</span><b class="v-rot">—</b></div>
            </div>
            <div class="rodape">
                <select onchange="mudarCenario('${m.id}', this.value)">
                    ${CENARIOS.map(c => `<option value="${c}">Cenário: ${ROTULOS[c]}</option>`).join("")}
                </select>
                <button onclick="enviarAgora('${m.id}')" title="Envia um grupo de 3 leituras agora">Enviar</button>
            </div>
            <div class="totais"></div>`;
        document.getElementById("maquinas").appendChild(card);
    }

    card.className = `maquina ${m.classificacao}`;
    const selo = card.querySelector(".selo");
    selo.className = `selo ${m.classificacao}`;
    selo.textContent = ROTULOS[m.classificacao] ?? m.classificacao;
    card.querySelector(".v-temp").textContent = m.temperatura == null ? "—" : `${num(m.temperatura)}°C`;
    card.querySelector(".v-fluido").textContent = num(m.fluido);
    card.querySelector(".v-rot").textContent = num(m.rotacao, 0);

    const select = card.querySelector("select");
    if (document.activeElement !== select) select.value = m.cenario;

    card.querySelector(".totais").textContent =
        `Última análise: ${hora(m.horarioAnalise)} · ${m.totalLeituras} leituras · ${m.totalAlertas} alertas · ${m.totalCriticos} críticos`;
}

async function atualizar() {
    let estado;
    try {
        const resposta = await fetch("?handler=Estado");
        estado = await resposta.json();
    } catch {
        return;
    }

    const pill = document.getElementById("estado");
    pill.className = `estado ${estado.rodando ? "rodando" : "parado"}`;
    pill.textContent = estado.rodando ? "● Simulando" : "○ Parado";

    const c = estado.contadores;
    document.getElementById("c-enviadas").textContent = c.enviadas;
    document.getElementById("c-aceitas").textContent = c.aceitas;
    document.getElementById("c-limitadas").textContent = c.limitadas;
    document.getElementById("c-naoautorizadas").textContent = c.naoAutorizadas;
    document.getElementById("c-falhas").textContent = c.falhas;
    document.getElementById("c-latencia").textContent = `${c.latenciaMediaMs} ms`;
    document.getElementById("c-taxa").textContent = c.leiturasPorSegundo;

    const servicos = document.getElementById("servicos");
    servicos.innerHTML = estado.servicos.length === 0
        ? `<span class="dica">Sem resposta do gateway.</span>`
        : estado.servicos.map(s => `<div class="servico"><span class="ponto ${s.saude}"></span>${s.nome}<small class="dica">${s.saude}</small></div>`).join("");

    document.getElementById("backend-info").innerHTML =
        (estado.backend.erro ? `<span class="falha">⚠ ${estado.backend.erro}</span> · ` : "") +
        `backend consultado às ${hora(estado.backend.atualizadoEm)}`;

    const ids = new Set(estado.maquinas.map(m => `m-${m.id}`));
    document.querySelectorAll("#maquinas .maquina").forEach(el => { if (!ids.has(el.id)) el.remove(); });
    estado.maquinas.forEach(cardMaquina);

    document.getElementById("log").innerHTML = estado.log
        .map(e => `<div class="${e.nivel}" title="${e.texto.replaceAll('"', "&quot;")}"><time>${hora(e.quando)}</time>${e.texto}</div>`)
        .join("");
}

atualizar();
setInterval(atualizar, 2000);
