const findings = {
  cpu: {
    score: 72,
    tone: "warn",
    sim: "Baixaria a prioridade dos pesados em segundo plano e sugeriria o plano Equilibrado. Nada fecha sozinho.",
  },
  disk: {
    score: 58,
    tone: "bad",
    sim: "Marcaria temporários seguros e caches de navegador (opt-in). Mostraria o tamanho antes de apagar.",
  },
  bat: {
    score: 81,
    tone: "ok",
    sim: "Abriria o relatório da bateria e o caminho do limite de carga no app do fabricante. Sem alterar o plano sozinho.",
  },
};

const scoreEl = document.getElementById("scoreNum");
const simChip = document.getElementById("simChip");
const simOut = document.getElementById("simOut");
const findingBtns = [...document.querySelectorAll(".finding")];

function activeFinding() {
  return findingBtns.find((b) => b.getAttribute("aria-pressed") === "true")?.dataset.id || "cpu";
}

function paint() {
  const id = activeFinding();
  const f = findings[id];
  scoreEl.textContent = String(f.score);
  scoreEl.dataset.tone = f.tone;
  const on = simChip.getAttribute("aria-pressed") === "true";
  simOut.innerHTML = on
    ? `<strong>Simulação:</strong> ${f.sim}`
    : "Toque em Simulação para ver o que mudaria sem alterar o Windows.";
}

findingBtns.forEach((btn) => {
  btn.addEventListener("click", () => {
    findingBtns.forEach((b) => b.setAttribute("aria-pressed", "false"));
    btn.setAttribute("aria-pressed", "true");
    paint();
  });
});

simChip.addEventListener("click", () => {
  const on = simChip.getAttribute("aria-pressed") === "true";
  simChip.setAttribute("aria-pressed", on ? "false" : "true");
  paint();
});

document.querySelectorAll("[data-cmd]").forEach((btn) => {
  btn.addEventListener("click", () => {
    const open = btn.getAttribute("aria-expanded") === "true";
    document.querySelectorAll("[data-cmd]").forEach((b) => b.setAttribute("aria-expanded", "false"));
    if (!open) btn.setAttribute("aria-expanded", "true");
  });
});

const clock = document.getElementById("clock");
function tick() {
  if (!clock) return;
  const now = new Date();
  clock.textContent = now.toLocaleTimeString("pt-BR", { hour: "2-digit", minute: "2-digit" });
}
tick();
setInterval(tick, 30_000);

const reduce = window.matchMedia("(prefers-reduced-motion: reduce)").matches;
if (!reduce && "IntersectionObserver" in window) {
  const io = new IntersectionObserver(
    (entries) => {
      entries.forEach((e, i) => {
        if (!e.isIntersecting) return;
        const el = e.target;
        el.style.setProperty("--i", String(Math.min(i, 4)));
        el.style.animationDelay = `${Math.min(i * 70, 280)}ms`;
        el.classList.add("is-in");
        io.unobserve(el);
      });
    },
    { rootMargin: "0px 0px -8% 0px", threshold: 0.08 },
  );
  document.querySelectorAll(".reveal").forEach((el) => io.observe(el));
} else {
  document.querySelectorAll(".reveal").forEach((el) => el.classList.add("is-in"));
}

const clip = document.querySelector(".media-clip video");
if (clip && reduce) {
  clip.pause();
  clip.removeAttribute("autoplay");
}

paint();
