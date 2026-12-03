// PreguntAIme website: streaming chat + departures board. No frameworks; text is always set with textContent.
"use strict";

const TOO_MANY = "Too many questions right now. Try again in a minute.";
const GENERIC_ERROR = "Something went wrong. Please try again.";
const reducedMotion = window.matchMedia("(prefers-reduced-motion: reduce)").matches;

/* ---------- Chat ---------- */

const sessionId = crypto.randomUUID();
const form = document.getElementById("ask-form");
const input = document.getElementById("question");
const askButton = document.getElementById("ask-button");
const log = document.getElementById("log");
const suggestionButtons = document.querySelectorAll(".suggestions button");
let busy = false;

form.addEventListener("submit", (event) => {
  event.preventDefault();
  ask(input.value);
});

for (const button of suggestionButtons) {
  button.addEventListener("click", () => ask(button.textContent));
}

async function ask(rawQuestion) {
  const question = rawQuestion.trim().slice(0, 500);
  if (!question || busy) {
    return;
  }

  setBusy(true);
  input.value = "";
  appendMessage("user", question).scrollIntoView({ block: "nearest", behavior: reducedMotion ? "auto" : "smooth" });
  const answer = appendMessage("agent streaming", "");

  try {
    const response = await fetch("/api/chat", {
      method: "POST",
      headers: { "Content-Type": "application/json", Accept: "text/event-stream" },
      body: JSON.stringify({ sessionId, message: question }),
    });

    if (response.status === 429) {
      answer.textContent = TOO_MANY;
    } else if (!response.ok || !response.body) {
      answer.textContent = GENERIC_ERROR;
    } else {
      await readServerSentEvents(response.body, (type, data) => {
        if (type === "error") {
          // The server ends the stream with a friendly message when the model fails.
          if (answer.textContent) {
            appendMessage("notice", data);
          } else {
            answer.textContent = data;
          }
        } else {
          answer.textContent += data;
        }
      });
    }
  } catch {
    if (!answer.textContent) {
      answer.textContent = GENERIC_ERROR;
    } else {
      appendMessage("notice", GENERIC_ERROR);
    }
  } finally {
    if (!answer.textContent) {
      answer.textContent = GENERIC_ERROR;
    }
    answer.classList.remove("streaming");
    setBusy(false);
  }
}

function appendMessage(kind, text) {
  const p = document.createElement("p");
  p.className = `msg ${kind}`;
  p.textContent = text;
  log.append(p);
  return p;
}

function setBusy(value) {
  busy = value;
  askButton.disabled = value;
  for (const button of suggestionButtons) {
    button.disabled = value;
  }
  // While busy, screen readers wait and then read the finished answer once.
  log.setAttribute("aria-busy", String(value));
}

// Minimal Server-Sent Events reader for a fetch() body: events are separated by a blank line,
// "event:" sets the type, several "data:" lines are joined with "\n".
async function readServerSentEvents(body, onEvent) {
  const reader = body.pipeThrough(new TextDecoderStream()).getReader();
  let buffer = "";

  for (;;) {
    const { value, done } = await reader.read();
    if (done) {
      break;
    }

    buffer += value;
    let boundary;
    while ((boundary = buffer.search(/\r?\n\r?\n/)) >= 0) {
      const block = buffer.slice(0, boundary);
      buffer = buffer.slice(boundary).replace(/^\r?\n\r?\n/, "");
      dispatch(block);
    }
  }

  if (buffer.trim()) {
    dispatch(buffer);
  }

  function dispatch(block) {
    let type = "message";
    const data = [];
    for (const line of block.split(/\r?\n/)) {
      if (!line || line.startsWith(":")) {
        continue;
      }
      const colon = line.indexOf(":");
      const field = colon < 0 ? line : line.slice(0, colon);
      let value = colon < 0 ? "" : line.slice(colon + 1);
      if (value.startsWith(" ")) {
        value = value.slice(1);
      }
      if (field === "event") {
        type = value;
      } else if (field === "data") {
        data.push(value);
      }
    }
    if (data.length > 0) {
      onEvent(type, data.join("\n"));
    }
  }
}

/* ---------- Departures board ---------- */

const board = document.querySelector(".board");
const rowsList = document.getElementById("board-rows");
const FLAP_CHARS = "ABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789./-&";
const BLANK = " ";

// Fixed number of tiles per column, like a real board. Shorter text is padded with blanks.
// The role column holds the longest full title (35 characters), so roles are never abbreviated.
const COLUMNS = [
  { className: "col-year", tiles: 4 },
  { className: "col-company", tiles: 16 },
  { className: "col-role", tiles: 35 },
  { className: "col-status", tiles: 9 },
];

const ANIMATION_MS = 1500;
const TICK_MS = 50;

loadBoard();

async function loadBoard() {
  let profile;
  try {
    const response = await fetch("/api/profile");
    if (!response.ok) {
      throw new Error(`HTTP ${response.status}`);
    }
    profile = await response.json();
  } catch {
    const item = document.createElement("li");
    item.className = "board-message";
    item.textContent = "Board temporarily unavailable";
    rowsList.append(item);
    return;
  }

  const tiles = [];
  const vias = [];
  (profile.experience ?? []).forEach((job, rowIndex) => {
    rowsList.append(boardRow(job, rowIndex, tiles, vias));
  });

  if (reducedMotion || !("IntersectionObserver" in window)) {
    settle(tiles, vias);
    return;
  }

  // Flip once, the first time the board scrolls into view.
  const observer = new IntersectionObserver((entries) => {
    if (entries.some((entry) => entry.isIntersecting)) {
      observer.disconnect();
      animate(tiles, vias);
    }
  }, { threshold: 0.3 });
  observer.observe(board);
}

// One row: an image-like element whose accessible name is the full text; the tiles are decoration.
// Wide screens show the role in tiles; narrower ones hide that column and show a "via" line instead.
function boardRow(job, rowIndex, tiles, vias) {
  const current = job.to === null || job.to === undefined;
  const year = String(job.from ?? "").slice(0, 4);
  const company = job.company ?? "";
  const role = job.role ?? "";
  const status = current ? "Boarding" : "Departed";
  const labels = [year, job.boardLabel?.company ?? company, role, status];

  const item = document.createElement("li");
  const row = document.createElement("div");
  row.className = `board-row ${current ? "boarding" : "departed"}`;
  row.setAttribute("role", "img");
  row.setAttribute("aria-label", `${year}, ${company}, ${role}, ${current ? "current" : "departed"}`);
  row.title = `${company} · ${role} (${year}${current ? ", current" : ""})`;

  const rowStart = tiles.length;
  COLUMNS.forEach((column, columnIndex) => {
    row.append(boardCell(column, labels[columnIndex], rowIndex, rowStart, tiles));
  });

  const via = document.createElement("span");
  via.className = "via";
  via.setAttribute("aria-hidden", "true");
  via.textContent = `via ${role}`;
  row.append(via);
  vias[rowIndex] = via;

  item.append(row);
  return item;
}

function boardCell(column, text, rowIndex, rowStart, tiles) {
  const cell = document.createElement("span");
  cell.className = `cell ${column.className}`;
  cell.setAttribute("aria-hidden", "true");

  const chars = [...text.toUpperCase()].slice(0, column.tiles);
  while (chars.length < column.tiles) {
    chars.push(" ");
  }

  for (const char of chars) {
    const tile = document.createElement("span");
    tile.className = "ch";
    tile.textContent = BLANK;
    cell.append(tile);
    tiles.push({ el: tile, final: char === " " ? BLANK : char, rowIndex, position: tiles.length - rowStart });
  }

  return cell;
}

function settle(tiles, vias) {
  for (const tile of tiles) {
    tile.el.textContent = tile.final;
  }
  for (const via of vias) {
    via.classList.add("shown");
  }
}

// Tiles start left to right with a small offset per row, flip through a few random characters
// and land on their final character; each row's "via" line fades in when that row has landed.
// The whole board finishes in ~1.5 s; a final pass guarantees every tile ends on the right
// character even if the timer was throttled.
function animate(tiles, vias) {
  const totalTicks = Math.floor(ANIMATION_MS / TICK_MS); // 30
  const tilesPerRow = COLUMNS.reduce((sum, column) => sum + column.tiles, 0);
  const rowLandsAt = [];
  const plan = tiles.map((tile) => {
    const startTick = Math.floor((tile.position / tilesPerRow) * 14) + tile.rowIndex; // up to 13 + 5
    const flips = Math.max(Math.min(3 + Math.floor(Math.random() * 8), totalTicks - startTick - 1), 0);
    rowLandsAt[tile.rowIndex] = Math.max(rowLandsAt[tile.rowIndex] ?? 0, startTick + flips);
    return { ...tile, startTick, flips };
  });

  let tick = 0;
  const timer = setInterval(() => {
    for (const tile of plan) {
      if (tick < tile.startTick || tile.flips < 0) {
        continue;
      }
      tile.el.textContent = tile.flips > 0
        ? FLAP_CHARS[Math.floor(Math.random() * FLAP_CHARS.length)]
        : tile.final;
      tile.flips--;
    }
    rowLandsAt.forEach((landsAt, rowIndex) => {
      if (landsAt === tick) {
        vias[rowIndex]?.classList.add("shown");
      }
    });
    tick++;
    if (tick >= totalTicks) {
      clearInterval(timer);
      settle(tiles, vias);
    }
  }, TICK_MS);
}
