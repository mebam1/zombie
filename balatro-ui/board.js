(() => {
  "use strict";
  const model = window.BoardModel;
  let state = model.initial();
  let panel = null;
  let episodeFlip = null;
  const revealedEpisodes = new Set();
  const episodeTitle = "멈춘 공방";
  const $ = (id) => document.getElementById(id);
  const dialog = $("details");
  const enemyArt = ["horde", "zombie", "horde"];
  const summarize = () => model.summaries(state);
  const disabled = (condition) => (condition ? " disabled" : "");
  const artwork = (type, className = "") =>
    '<img alt="" class="' + className + '" src="assets/' + type + '.png">';
  const set = (id, value) => {
    $(id).textContent = value;
  };

  function fit() {
    const scale = Math.min(innerWidth / 1440, innerHeight / 870);
    document.documentElement.style.setProperty("--scale", scale);
  }
  function map(totals) {
    const canvas = $("map");
    const ctx = canvas.getContext("2d");
    const width = canvas.width,
      height = canvas.height;
    ctx.clearRect(0, 0, width, height);
    const curve = (x, top, rise) =>
      top + rise * ((x - width / 2) / (width / 2)) ** 2;
    [46, 116, 186].forEach((top, index) => {
      ctx.beginPath();
      ctx.strokeStyle = index === 2 ? "#abd7b677" : "#81b9a56e";
      ctx.lineWidth = 2;
      ctx.setLineDash([5, 6]);
      for (let x = 8; x < width - 8; x += 3) {
        const y = curve(x, top, 105);
        if (x === 8) ctx.moveTo(x, y);
        else ctx.lineTo(x, y);
      }
      ctx.stroke();
    });
    ctx.setLineDash([]);
    const count = state.wallMax,
      start = 25,
      stride = (width - 2 * start) / count;
    const bricks = {
      intact: ["#be714c", "#e0a46c", "#844732"],
      threatened: ["#ffc461", "#ffdd88", "#844732"],
      repairing: ["#60aba1", "#99d9be", "#346b64"],
      missing: ["#21463c", "#456554", "#122f2a"],
    };
    for (let i = 0; i < count; i++) {
      const x = start + (i + 0.5) * stride,
        y = curve(x, 258, 67);
      ctx.save();
      ctx.translate(x, y);
      ctx.rotate(Math.atan((268 * (x - width / 2)) / ((width / 2) * width)));
      const intact = i < state.wall;
      const survives = i < totals.wallAfter;
      const [face, top, edge] = intact
        ? survives
          ? bricks.intact
          : bricks.threatened
        : survives
          ? bricks.repairing
          : bricks.missing;
      const size = stride - 2;
      ctx.fillStyle = "#16362d";
      ctx.fillRect(-size / 2, 0, size, 20);
      ctx.fillStyle = face;
      ctx.fillRect(-size / 2, -4, size, 18);
      ctx.fillStyle = top;
      ctx.fillRect(-size / 2, -4, size, 3);
      ctx.fillStyle = edge;
      ctx.fillRect(-size / 2, 11, size, 4);
      ctx.restore();
    }
  }

  function inputBadge(resource, kind, need, assigned, description) {
    const mark =
      kind === "lock" ? '<i class="lock-icon" aria-hidden="true"></i>' : "-";
    return `<span class="input-badge" data-kind="${kind}" data-assigned="${assigned === need}" data-partial="${assigned > 0 && assigned < need}" role="img" title="${description}" aria-label="${description}">${resource}: ${mark}${need}</span>`;
  }

  function cardFace(name, inputs, art, meter, effect, auto = false) {
    const badges = inputs ? `<span class="card-inputs">${inputs}</span>` : "";
    const autoMark = auto
      ? '<span class="auto-mark is-auto" role="img" aria-label="자동 재구매 켜짐" title="자동 재구매 켜짐">↻</span>'
      : "";
    return `<span class="card-head"><b class="card-name">${name}</b>${badges}</span>
      ${artwork(art, "card-art")}
      ${meter}
      <span class="card-effect"><span class="effect-text">${effect}</span>${autoMark}</span>`;
  }

  function threatFace(enemy, art, meter, effect) {
    const soldiers = enemy.assigned ?? 0;
    const ammo = enemy.ammo ?? 0;
    const crew = inputBadge(
      "군인",
      "lock",
      enemy.need,
      soldiers,
      `처치까지 군인 ${enemy.need}명 필요, 현재 ${soldiers}명 배정`,
    );
    const weapons = inputBadge(
      "무기",
      "spend",
      enemy.hp,
      ammo,
      `처치에 무기 ${enemy.hp}개 필요, 이번 턴 ${ammo}개 예약`,
    );
    return cardFace(enemy.name, crew + weapons, art, meter, effect);
  }

  function renderEnemy(e, i, totals) {
    const x = [32, 55, 76][i],
      y = [117, 72, 22][i];
    const mx = [29, 54, 79][i],
      my = [67, 38, 10][i],
      angle = [-9, 2, 10][i];
    const killed = totals.canSettle && totals.enemiesAfter[i].hp === 0;
    const effect = killed
      ? "결산 시 처치"
      : e.distance === 1
        ? "이번 턴 벽 공격"
        : "도달 시 벽 공격";
    return `<button class="threat ${e.assigned === e.need ? "committed" : ""}" data-action="enemy" data-index="${i}"
      style="--x:${x}%;--y:${y}px;--mx:${mx}%;--my:${my}px;--angle:${angle}deg">
      ${threatFace(e, enemyArt[i], enemyMeter(e, i, totals), effect)}</button>`;
  }
  function durabilityMeter(current, after, capacity, label = "내구도") {
    const cells = Array.from({ length: capacity }, (_, i) => {
      const filled = i < current;
      const next = i < after;
      const style = filled
        ? next
          ? "steady"
          : "lost"
        : next
          ? "gained"
          : "empty-state";
      return `<i class="${style}" aria-hidden="true"></i>`;
    });
    return `<span class="durability" role="img" aria-label="${label} ${current}에서 ${after}, 최대 ${capacity}">${cells.join("")}</span>`;
  }
  function enemyMeter(enemy, index, totals) {
    return durabilityMeter(
      enemy.hp,
      totals.canSettle ? totals.enemiesAfter[index].hp : enemy.hp,
      enemy.hp,
      "체력",
    );
  }
  function slotMeter(index, totals) {
    const current = state.cards[index];
    const next = totals.canSettle ? totals.cardsAfter[index] : current;
    const replaced =
      current &&
      !current.ghost &&
      totals.canSettle &&
      totals.replacements.includes(index);
    return durabilityMeter(
      current?.dur || 0,
      replaced ? 0 : next?.dur || 0,
      Math.max(current?.maxDur || 0, next?.maxDur || 0),
    );
  }
  function businessEffect(card) {
    if (card.type === "training") return `${card.remaining}턴 뒤 군인으로 전환`;
    if (card.type === "rescue") return `${card.remaining}턴 뒤 노동자 +2`;
    return model.meta[card.type].output;
  }

  function renderCard(card, index, totals) {
    const col = index % 5,
      row = Math.floor(index / 5);
    const x = [13, 31.5, 50, 68.5, 87][col];
    const y = [35, 10, 0, 10, 35][col] + row * 157;
    const angle = [-10, -5, 0, 5, 10][col];
    const pos = `style="--x:${x}%;--y:${y}px;--angle:${angle}deg" data-index="${index}"`;
    if (card?.event) {
      const revealed = revealedEpisodes.has(index);
      const label = revealed ? episodeTitle + " 다시 열기" : "에피소드 카드 뒤집기";
      return `<button class="biz episode-card" ${pos} data-action="episode" data-revealed="${revealed}" aria-haspopup="dialog" aria-label="${label}">
        <span class="episode-turner" aria-hidden="true">
          <span class="episode-back"><span class="episode-seal">!</span><span class="episode-back-label">에피소드</span></span>
          <span class="episode-front">${artwork(card.type, "card-art")}<b>${episodeTitle}</b></span>
        </span></button>`;
    }
    const order = state.orders[index];
    const type = order || card?.type;
    if (!type) {
      return `<button class="biz empty" ${pos} data-action="shop"><strong>＋</strong><small>빈 자리</small></button>`;
    }
    const meter = slotMeter(index, totals);
    const m = model.meta[type];
    if (!card || card.ghost) {
      const buying = order || totals.replacements.includes(index);
      const cost = inputBadge(
        "통조림",
        "spend",
        m.price,
        buying ? m.price : 0,
        `구매 비용 통조림 ${m.price}개`,
      );
      const status = order
        ? "구매 예약"
        : card.auto
          ? "자동 구매 대기"
          : index === workshopSlot && state.eventChoice
            ? "공방 자리"
            : "구매 실패";
      return `<button class="biz ghost" ${pos} data-action="shop">${cardFace(m.name, cost, type, meter, status)}</button>`;
    }
    const role = m.role === "soldier" ? "군인" : "노동자";
    const crew = inputBadge(
      role,
      "lock",
      1,
      card.assigned,
      `${role} 1명 필요, 현재 ${card.assigned}명 배정`,
    );
    return `<button class="biz card" ${pos} data-action="business">
      ${cardFace(m.name, crew, type, meter, businessEffect(card), card.auto)}</button>`;
  }
  function resourceAmount(current, after, canSettle) {
    const delta = after - current;
    if (!canSettle || delta === 0) return String(current);
    const direction = delta > 0 ? "gain" : "loss";
    const signed = delta > 0 ? "+" + delta : String(delta);
    return `${current}<small class="resource-delta ${direction}">(${signed})</small>`;
  }
  function render() {
    const t = summarize();
    const amount = (current, after) =>
      resourceAmount(current, after, t.canSettle);
    $("worker-count").innerHTML =
      amount(t.freeWorkers, t.freeWorkersAfter) +
      "/" +
      amount(state.workers, t.workersAfter);
    $("soldier-count").innerHTML =
      amount(t.freeSoldiers, t.freeSoldiersAfter) +
      "/" +
      amount(state.soldiers, t.soldiersAfter);
    $("food-total").innerHTML = amount(state.food, t.foodAfter);
    $("ammo-total").innerHTML = amount(state.weapons, t.ammoAfter);
    $("lead-total").innerHTML = amount(state.leadership, t.leadAfter);
    set(
      "slot-count",
      state.cards.filter((c) => c && !c.ghost).length +
        " / " +
        state.cards.length +
        "칸 가동 가능",
    );
    const horizon = state.horizon;
    $("distant-threat").innerHTML = threatFace(
      horizon,
      "horde",
      durabilityMeter(horizon.hp, horizon.hp, horizon.hp, "체력"),
      "도달 시 벽 공격",
    );
    $("enemies").innerHTML = state.enemies
      .map((enemy, index) => renderEnemy(enemy, index, t))
      .join("");
    $("business-grid").innerHTML = state.cards
      .map((card, index) => renderCard(card, index, t))
      .join("");
    $("settle").title = t.reason || "이번 배치의 결산 보기";
    map(t);
  }
  function step(label, value, action, minus, plus) {
    return (
      '<div class="controlrow"><span>' +
      label +
      '</span><div class="step"><button data-op="' +
      action +
      '" data-delta="-1" aria-label="' +
      label +
      ' 줄이기"' +
      disabled(!minus) +
      ">−</button><b>" +
      value +
      '</b><button data-op="' +
      action +
      '" data-delta="1" aria-label="' +
      label +
      ' 늘리기"' +
      disabled(!plus) +
      ">＋</button></div></div>"
    );
  }
  function choice(
    label,
    secondary,
    op,
    value,
    selected = false,
    blocked = false,
  ) {
    return (
      '<button class="choice ' +
      (selected ? "selected" : "") +
      '" data-op="' +
      op +
      '" data-value="' +
      value +
      '"' +
      disabled(blocked) +
      "><b>" +
      label +
      "</b><small>" +
      secondary +
      "</small></button>"
    );
  }
  function resultRow(label, value) {
    return (
      '<div class="resultrow"><span>' +
      label +
      "</span><b>" +
      value +
      "</b></div>"
    );
  }
  const workshopSlot = 2;
  function workshopReinforcement(bonus) {
    const base = model.meta.workshop.maxDur;
    return durabilityMeter(base, base + bonus, base + bonus);
  }
  function episodeEffect(id) {
    if (id === "transfer")
      return "다음 공방 내구도 " + workshopReinforcement(2);
    if (id === "restore")
      return (
        "공방 복구 " +
        durabilityMeter(0, 2, model.meta.workshop.maxDur) +
        " · 재구매 비용 없음"
      );
    return "무기 +2";
  }
  const episodeChoices = {
    basic: { label: "부품을 녹여 무기로 만든다", cost: 0 },
    transfer: {
      label: "부품을 다음 공방에 옮겨 단다",
      cost: 2,
    },
    restore: {
      label: "설비를 고쳐서 계속 쓴다",
      cost: 3,
    },
  };
  function episodePanel() {
    const selected = episodeChoices[state.eventChoice];
    if (selected) {
      return `<p class="dialog-kicker">공방 자리 · 처리 완료</p>
        <h3>${selected.label}</h3><p class="notice">${episodeEffect(state.eventChoice)}</p>
        ${resultRow("사용한 지도력", selected.cost)}
        ${resultRow("이번 턴 수입을 포함한 지도력", state.leadership + 3)}
        ${panel.cancelledPolicy ? '<p class="notice">지도력이 부족해 ‘' + model.policies[panel.cancelledPolicy].name + "’ 예약이 해제되었습니다.</p>" : ""}
        <button class="button confirm" data-op="showPolicy">공방 정책 보기</button>`;
    }
    const shiftCost = model.policies.workshop.cost;
    const options = Object.entries(episodeChoices)
      .map(([id, option]) => {
        const balance = state.leadership + 3 - option.cost;
        const timing =
          balance >= shiftCost
            ? "교대 근무 가능"
            : "교대 근무까지 " + (shiftCost - balance) + "점";
        return `<button class="episode-choice" data-op="event" data-value="${id}"${disabled(state.leadership < option.cost)}>
        <span><b>${option.label}</b><small>${option.cost === 0 ? "기본 · 지도력 0" : "지도력 " + option.cost}</small></span>
        <span class="effect">${episodeEffect(id)}</span>
        <span class="policy-forecast">턴 수입 후 ${balance}점 · ${timing}</span></button>`;
      })
      .join("");
    return `<div class="episode-report">${artwork("workshop")}<p>공방이 멈췄습니다. 설비를 뜯어내던 직원들이 아직 쓸 만한 부품을 찾았다고 보고합니다. 회사는 직원들의 주인의식에 감사드립니다.</p></div>
      <div class="episode-options">${options}</div>
      <p class="notice">자동 재구매 ${state.cards[workshopSlot].auto ? "켜짐 · 통조림 " + model.meta.workshop.price + "개" : "꺼짐"}<br>넘긴 사건은 기본 선택으로 처리합니다. 식사 후에도 자리가 비어 있으면 자동 재구매를 시도합니다.</p>`;
  }
  function paintPanel() {
    const { kind, index } = panel,
      t = summarize();
    dialog.classList.toggle("tech-dialog", kind === "policy");
    let title,
      html = "";
    if (kind === "enemy") {
      const e = state.enemies[index];
      title = e.name;
      html =
        artwork(enemyArt[index], "detail-img") +
        resultRow("체력", enemyMeter(e, index, t)) +
        resultRow("거리", e.distance) +
        step(
          "군인 배정",
          e.assigned + " / " + e.need,
          "soldier",
          e.assigned > 0,
          e.assigned < e.need && t.freeSoldiers > 0,
        ) +
        step(
          "무기 예약",
          e.ammo + " / " + e.hp,
          "ammo",
          e.ammo > 0,
          e.assigned === e.need && e.ammo < e.hp && t.availableAmmo > 0,
        ) +
        '<p class="notice">결산 후 ' +
        (e.hp === e.ammo ? "처치" : "생존") +
        " · 가용 군인 " +
        t.freeSoldiers +
        "/" +
        state.soldiers +
        "</p>";
    } else if (kind === "episode") {
      title = episodeTitle;
      html = episodePanel();
    } else if (kind === "business") {
      const c = state.cards[index],
        m = model.meta[c.type],
        soldier = m.role === "soldier";
      title = m.name;
      html =
        artwork(c.type, "detail-img") +
        resultRow("내구도", slotMeter(index, t)) +
        (t.canSettle && t.replacements.includes(index)
          ? resultRow(
              "자동 재구매",
              durabilityMeter(
                0,
                t.cardsAfter[index].dur,
                t.cardsAfter[index].maxDur,
              ),
            )
          : "") +
        step(
          soldier ? "군인 배정" : "노동자 배정",
          c.assigned + " / 1",
          "worker",
          !c.locked && c.assigned > 0,
          !c.locked &&
            !c.assigned &&
            (soldier ? t.freeSoldiers : t.freeWorkers) > 0,
        ) +
        (c.locked
          ? '<p class="notice">완료될 때까지 배정 인원을 변경할 수 없습니다.</p>'
          : "") +
        '<div class="controlrow"><span>자동 재구매</span><button class="minor ' +
        (c.auto ? "selected" : "") +
        '" data-op="auto" aria-pressed="' +
        c.auto +
        '">' +
        (c.auto ? "켜짐 ✓" : "꺼짐") +
        "</button></div>" +
        resultRow("효과", businessEffect(c));
    } else if (kind === "shop") {
      const c = state.cards[index];
      title = c ? model.meta[c.type].name + " 재구매" : "사업 카드 구매";
      html =
        "<p>결산 때 식사를 마친 뒤 구매합니다. 예약을 반영한 잔여 통조림은 " +
        t.foodAfter +
        '개입니다.</p><div class="dialog-actions">';
      for (const [key, m] of Object.entries(model.meta)) {
        if (c && c.type !== key) continue;
        const current = state.orders[index] === key;
        html += choice(
          m.name + " · " + m.output,
          current ? "예약 취소" : "통조림 " + m.price,
          "order",
          key,
          current,
          !current &&
            m.price >
              t.foodAfter +
                (state.orders[index]
                  ? model.meta[state.orders[index]].price
                  : 0) +
                (t.replacements.includes(index) ? m.price : 0),
        );
      }
      html += "</div>";
      if (c)
        html +=
          '<div class="controlrow"><span>자동 재구매</span><button class="minor" data-op="auto">' +
          (c.auto ? "켜짐 ✓" : "꺼짐") +
          "</button></div>";
    } else if (kind === "policy") {
      html = window.PolicyTree.render(
        state,
        panel,
        resourceAmount(state.leadership, t.leadAfter, t.canSettle),
        durabilityMeter,
      );
    } else if (kind === "horizon") {
      title = state.horizon.name;
      html =
        artwork("horde", "detail-img") +
        resultRow(
          "체력",
          durabilityMeter(
            state.horizon.hp,
            state.horizon.hp,
            state.horizon.hp,
            "체력",
          ),
        ) +
        "<p>필요 군인 " +
        state.horizon.need +
        '명</p><p class="notice">거리 칸에 진입하면 군인과 무기를 배정할 수 있습니다.</p>';
    } else if (kind === "reset") {
      title = "배치를 처음으로";
      html =
        '<p>인원과 무기 배정, 사건 선택, 구매 예약을 10턴의 처음 상태로 되돌립니다.</p><button class="button confirm" data-op="reset">10턴 배치 초기화</button>';
    } else {
      const result = model.settle(state);
      if (!result) {
        title = "배치 확인";
        html = "<p>" + t.reason + "</p>";
      } else {
        title = "10턴 결산";
        html =
          resultRow("통조림", state.food + " → " + result.foodAfter) +
          resultRow("무기", state.weapons + " → " + result.ammoAfter) +
          resultRow("지도력", state.leadership + " → " + result.leadAfter) +
          '<p class="notice">생산한 통조림 ' +
          result.producedFood +
          " · 식비 " +
          result.meal +
          " · 구매 " +
          (result.purchaseCost + result.replacementCost) +
          "<br>좀비 " +
          result.kills +
          "장 처치</p>" +
          resultRow(episodeTitle, episodeEffect(result.eventChoice)) +
          resultRow(
            "그 자리의 결산 후 상태",
            result.cardsAfter[workshopSlot]?.ghost
              ? result.slotBonusesAfter[workshopSlot]
                ? "다음 공방 " +
                  workshopReinforcement(result.slotBonusesAfter[workshopSlot])
                : "빈 자리"
              : "공방 " + slotMeter(workshopSlot, result),
          ) +
          (result.policy
            ? "<p>정책 적용 · " + model.policies[result.policy].name + "</p>"
            : "") +
          '<button class="button confirm" data-op="close">10턴 배치 다시 보기</button>';
      }
    }
    $("dialog-body").innerHTML =
      (title ? '<h2 id="panel-title">' + title + "</h2>" : "") + html;
    dialog.setAttribute("aria-labelledby", "panel-title");
  }
  function openPanel(kind, index) {
    cancelEpisodeFlip();
    const fromEpisode = dialog.open && panel?.kind === "episode";
    panel = { kind, index };
    if (kind === "policy") {
      const selected = fromEpisode
        ? "workshop"
        : state.policyOrder || "workshop";
      Object.assign(panel, window.PolicyTree.initialSelection(selected));
      panel.fromEpisode = fromEpisode;
      if (
        !fromEpisode &&
        !state.policyOrder &&
        matchMedia("(min-width: 1100px)").matches
      )
        panel.group = "all";
    }
    paintPanel();
    if (!dialog.open) dialog.showModal();
    dialog.scrollTop = 0;
    if (kind === "policy") {
      const selected = dialog.querySelector(".tech-node[aria-pressed=true]");
      selected.focus({ preventScroll: true });
      revealPolicy(selected);
    }
  }
  function revealPolicy(node) {
    const scroll = dialog.querySelector(".tech-scroll");
    const frame = scroll.getBoundingClientRect();
    const target = node.getBoundingClientRect();
    if (target.right > frame.right)
      scroll.scrollLeft += target.right - frame.right + 6;
    else if (target.left < frame.left)
      scroll.scrollLeft -= frame.left - target.left + 6;
  }
  function cancelEpisodeFlip() {
    if (!episodeFlip) return;
    episodeFlip.onfinish = null;
    episodeFlip.cancel();
    episodeFlip = null;
  }
  function openEpisode(button, index) {
    if (revealedEpisodes.has(index)) {
      openPanel("episode", index);
      return;
    }
    const turner = button.querySelector(".episode-turner");
    if (episodeFlip?.effect.target === turner) return;
    cancelEpisodeFlip();

    function showEpisode() {
      revealedEpisodes.add(index);
      button.dataset.revealed = "true";
      button.setAttribute("aria-label", episodeTitle + " 다시 열기");
      openPanel("episode", index);
    }

    if (matchMedia("(prefers-reduced-motion: reduce)").matches || !turner.animate) {
      showEpisode();
      return;
    }
    episodeFlip = turner.animate(
      [
        { transform: "rotateY(0deg)" },
        { transform: "rotateY(180deg)", offset: 0.74 },
        { transform: "rotateY(180deg)" },
      ],
      { duration: 640, easing: "ease-in-out", fill: "forwards" },
    );
    episodeFlip.onfinish = showEpisode;
  }
  document.addEventListener("keydown", (event) => {
    if (event.key === "Escape" && episodeFlip) cancelEpisodeFlip();
  });
  document.querySelector(".playmat").addEventListener("click", (event) => {
    const button = event.target.closest("[data-action]");
    if (!button) return;
    const index = Number(button.dataset.index);
    if (button.dataset.action === "episode") openEpisode(button, index);
    else openPanel(button.dataset.action, index);
  });
  $("policy-open").onclick = () => openPanel("policy");
  $("settle").onclick = () => openPanel("result");
  $("reset").onclick = () => openPanel("reset");
  dialog.addEventListener("click", (event) => {
    if (event.target === dialog) {
      const r = dialog.getBoundingClientRect();
      if (
        event.clientX < r.left ||
        event.clientX > r.right ||
        event.clientY < r.top ||
        event.clientY > r.bottom
      )
        dialog.close();
      return;
    }
    const b = event.target.closest("[data-op]");
    if (!b) return;
    const { op, value } = b.dataset,
      i = panel.index,
      d = Number(b.dataset.delta);
    // The second click of a double-click can land on a choice in the newly opened dialog.
    if (op === "event" && event.detail > 1) return;
    if (op === "close") {
      dialog.close();
      return;
    }
    if (op === "showPolicy") {
      openPanel("policy", i);
      return;
    }
    if (
      panel.kind === "policy" &&
      ["inspectPolicy", "policyGroup", "policy"].includes(op)
    ) {
      const scroll = dialog.querySelector(".tech-scroll").scrollLeft;
      const top = dialog.scrollTop;
      if (op === "inspectPolicy") panel.selected = value;
      if (op === "policyGroup") window.PolicyTree.switchGroup(panel, value);
      if (op === "policy") {
        if (!model.policy(state, value)) return;
        render();
      }
      paintPanel();
      dialog.querySelector(".tech-scroll").scrollLeft =
        op === "policyGroup" ? 0 : scroll;
      dialog.scrollTop = top;
      dialog
        .querySelector(`[data-op="${op}"][data-value="${value}"]`)
        .focus({ preventScroll: true });
      if (op === "policyGroup")
        revealPolicy(dialog.querySelector(".tech-node[aria-pressed=true]"));
      return;
    }
    if (op === "reset") {
      revealedEpisodes.clear();
      state = model.initial();
      render();
      dialog.close();
      $("reset").focus();
      return;
    }
    const ops = {
      worker: () => model.assign(state, "card", i, d),
      soldier: () => model.assign(state, "enemy", i, d),
      ammo: () => model.arm(state, i, d),
      auto: () => model.setAuto(state, i, !state.cards[i].auto),
      event: () => model.episode(state, value),
      order: () =>
        model.purchase(state, i, state.orders[i] === value ? null : value),
    };
    const previousPolicy = state.policyOrder;
    if (!ops[op] || !ops[op]()) return;
    if (op === "event") {
      revealedEpisodes.delete(i);
      if (previousPolicy && !state.policyOrder) panel.cancelledPolicy = previousPolicy;
    }
    const selector =
      '[data-op="' +
      op +
      '"]' +
      (b.dataset.delta ? '[data-delta="' + d + '"]' : "") +
      (value ? '[data-value="' + value + '"]' : "");
    render();
    paintPanel();
    const focus =
      dialog.querySelector(selector + ":not(:disabled)") ||
      dialog.querySelector(".dialog-close button");
    focus.focus({ preventScroll: true });
  });
  dialog.addEventListener("close", () => {
    // A queued close event may arrive after another card has reopened the dialog.
    if (dialog.open) return;
    if (panel?.kind === "episode" || panel?.fromEpisode) {
      document
        .querySelector('.biz[data-index="' + panel.index + '"]')
        ?.focus({ preventScroll: true });
    } else if (panel?.kind === "policy") {
      $("policy-open").focus({ preventScroll: true });
    } else if (
      panel?.kind === "business" ||
      panel?.kind === "enemy" ||
      panel?.kind === "shop"
    ) {
      document
        .querySelector(
          '[data-action="' +
            panel.kind +
            '"][data-index="' +
            panel.index +
            '"]',
        )
        ?.focus({ preventScroll: true });
    }
    panel = null;
  });
  fit();
  render();
  addEventListener("resize", fit);
})();
