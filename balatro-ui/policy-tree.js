(function policyTree() {
  "use strict";
  const model = window.BoardModel;
  const groups = {
    all: { name: "전체", types: Object.keys(model.meta) },
    production: { name: "생산", types: ["provision", "workshop"] },
    defense: { name: "방벽", types: ["repair"] },
    crew: { name: "인력", types: ["training", "rescue"] },
  };
  const statuses = {
    owned: { label: "개방됨", mark: "✓" },
    available: { label: "개방 가능", mark: "+" },
    reserved: { label: "예약", mark: "◆" },
    unaffordable: { label: "지도력 부족", mark: "−" },
    locked: { label: "선행 정책 필요", mark: "×" },
  };
  function initialSelection(id) {
    const { type } = model.policies[id];
    const group = Object.keys(groups).find(
      (key) => key !== "all" && groups[key].types.includes(type),
    );
    return { group, selected: id };
  }
  function switchGroup(view, group) {
    view.group = group;
    if (!groups[group].types.includes(model.policies[view.selected].type))
      view.selected =
        group === "production" ? "workshop" : groups[group].types[0];
  }
  function medallion(state, id, selected) {
    const node = model.policies[id];
    const status = model.policyStatus(state, id);
    const symbol = statuses[status];
    const cost = node.cost ? `지도력 ${node.cost}` : "기본 개방";
    const image = node.requires ? `policy/${id}` : node.type;
    return `<button type="button" class="tech-node" data-op="inspectPolicy" data-value="${id}" data-state="${status}" aria-pressed="${id === selected}" aria-label="${node.name}, ${symbol.label}, ${cost}">
      <span class="tech-emblem"><img alt="" src="assets/${image}.png"><i aria-hidden="true" class="tech-mark">${symbol.mark}</i></span>
      <span class="tech-caption">${node.name}</span><small class="tech-cost">${cost}</small></button>`;
  }
  function branch(state, type, selected) {
    const policies = Object.entries(model.policies).filter(
      ([, node]) => node.type === type,
    );
    const [permit] = policies.find(([, node]) => !node.requires);
    const children = policies.filter(([, node]) => node.requires === permit);
    return `<div class="tech-branch" role="group" aria-label="${model.meta[type].name} 줄기">
      <div class="tech-root-row">${medallion(state, permit, selected)}</div>
      <div class="tech-leaf-row">${children.map(([id]) => medallion(state, id, selected)).join("")}</div></div>`;
  }
  function details(state, id, meter) {
    const node = model.policies[id];
    const card = model.meta[node.type];
    const status = model.policyStatus(state, id);
    const budget = state.leadership + 3;
    const actions = {
      owned: "개방 완료",
      locked: "선행 정책 필요",
      unaffordable: `지도력 ${Math.max(0, node.cost - budget)} 부족`,
      available: state.policyOrder ? "예약 변경" : "개방 예약",
      reserved: "예약 취소",
    };
    let note = "";
    if (status === "available" || status === "reserved") {
      const current = state.policyOrder;
      note =
        current && current !== id
          ? `예약 중인 ‘${model.policies[current].name}’ 대신 이 정책을 엽니다.`
          : `턴 결산 시 개방 · 개방 후 지도력 ${budget - node.cost}`;
    }
    let effect = node.effect;
    if (node.kind === "내구도")
      effect = `기존 카드와 새 카드의 내구도가 늘어납니다. ${meter(card.maxDur, card.maxDur + 2, card.maxDur + 2)}`;
    else if (id === "repair")
      effect = `한 번 수리할 때 복구하는 벽이 늘어납니다. ${meter(5, 7, 7, "수리량")}`;
    const prerequisite = node.requires
      ? model.policies[node.requires].name
      : "없음";
    return `<aside class="tech-detail" aria-labelledby="tech-selected-name">
      <img class="tech-portrait" src="assets/${node.type}.png" alt="">
      <span class="tech-kind">${card.name} · ${node.kind}</span><h3 id="tech-selected-name">${node.name}</h3>
      <p class="tech-effect">${effect}</p>
      ${id === "workshop" ? "<blockquote>공방은 이제 쉬지 않습니다. 직원 여러분도 그렇습니다.</blockquote>" : ""}
      <dl class="tech-facts"><div><dt>선행 정책</dt><dd>${prerequisite}</dd></div>
        <div><dt>개방 비용</dt><dd>${node.cost ? `지도력 ${node.cost}` : "무료"}</dd></div></dl>
      <button type="button" class="tech-commit" data-op="policy" data-value="${id}"${["reserved", "available"].includes(status) ? "" : " disabled"}>${actions[status]}</button>
      ${note ? `<small class="tech-note">${note}</small>` : ""}</aside>`;
  }
  function render(state, view, balance, meter) {
    const { group, selected } = view;
    const tabs = Object.entries(groups).map(
      ([id, tab]) =>
        `<button type="button" class="tech-tab" data-op="policyGroup" data-value="${id}" aria-pressed="${group === id}">${tab.name}</button>`,
    );
    const types = groups[group].types;
    const key = Object.entries(statuses).map(
      ([id, entry]) =>
        `<span data-state="${id}">${entry.mark} ${entry.label}</span>`,
    );
    return `<div class="tech-shell">
      <header class="tech-mast"><div class="tech-balance"><span>지도력</span><b>${balance}</b></div><h2 id="panel-title">정책 체계도</h2></header>
      <nav class="tech-tabs" aria-label="정책 분야">${tabs.join("")}</nav>
      <div class="tech-body"><div class="tech-map">
        <div class="tier-rail"><div class="tier-label"><b>I</b><span>사업 인가</span></div><div class="tier-label"><b>II</b><span>시설 개선</span></div></div>
        <div class="tech-scroll"><div class="tech-branches" style="--branches:${types.length}">${types.map((type) => branch(state, type, selected)).join("")}</div></div>
      </div>${details(state, selected, meter)}</div>
      <div class="tech-key" aria-label="정책 상태">${key.join("")}</div></div>`;
  }
  window.PolicyTree = { initialSelection, switchGroup, render };
})();
