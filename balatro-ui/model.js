/* A single, repeatable planning turn. Loaded as a classic script for file:// use. */
(() => {
  "use strict";

  const meta = {
    provision: {
      name: "조달",
      role: "worker",
      price: 4,
      maxDur: 5,
      duration: 1,
      output: "통조림 +6",
      upgrade: "통조림 +6 → +8",
    },
    workshop: {
      name: "공방",
      role: "worker",
      price: 4,
      maxDur: 6,
      duration: 1,
      output: "무기 +2",
      upgrade: "무기 +2 → +3",
    },
    repair: {
      name: "수리",
      role: "worker",
      price: 4,
      maxDur: 5,
      duration: 1,
      output: "벽 체력 +5",
      upgrade: "벽 체력 +5 → +7",
    },
    training: {
      name: "훈련소",
      role: "worker",
      price: 5,
      maxDur: 4,
      duration: 2,
      output: "2턴 뒤 군인 +1",
      upgrade: "훈련 2턴 → 1턴",
    },
    rescue: {
      name: "구조",
      role: "soldier",
      price: 6,
      maxDur: 6,
      duration: 3,
      output: "3턴 뒤 노동자 +2",
      upgrade: "구조 3턴 → 2턴",
    },
  };

  const workshopSlot = 2;
  const episodeCosts = { basic: 0, transfer: 2, restore: 3 };
  const policies = {};
  for (const [type, card] of Object.entries(meta)) {
    const permit = type + "Permit";
    const workshop = type === "workshop";
    const freePermit = type === "provision" || type === "training";
    policies[permit] = {
      name: workshop ? "공방 인가" : card.name + " 구매권",
      type,
      kind: "해금",
      cost: freePermit ? 0 : 6,
      requires: null,
      effect: card.name + " 카드를 살 수 있다.",
    };
    policies[type] = {
      name: workshop ? "교대 근무" : card.name + " 강화",
      type,
      kind: "강화",
      cost: workshop ? 10 : 12,
      requires: permit,
      effect: workshop
        ? "공방 한 장의 산출이 무기 2개에서 3개로 늘어난다."
        : card.upgrade,
    };
    policies[type + "Durability"] = {
      name: workshop ? "정기 점검" : card.name + " 내구도",
      type,
      kind: "내구도",
      cost: workshop ? 8 : 9,
      requires: permit,
      effect: card.name + "의 현재·최대 내구도가 2 늘어난다.",
    };
  }

  function business(type, dur, assigned = 0, auto = true) {
    return {
      type,
      dur,
      maxDur: meta[type].maxDur,
      assigned,
      auto,
      remaining: meta[type].duration,
      locked: false,
      event: false,
      ghost: dur === 0,
    };
  }

  function initial() {
    const cards = [
      business("provision", 3, 1),
      business("provision", 2, 1),
      business("workshop", 0),
      business("workshop", 6, 1),
      business("repair", 5, 0, false),
      business("training", 3, 0, false),
      business("rescue", 4, 1),
      business("provision", 0, 0, false),
      null,
      null,
    ];
    cards[workshopSlot].event = true;
    cards[6].remaining = 2;
    cards[6].locked = true;
    return {
      turn: 10,
      workers: 7,
      soldiers: 3,
      food: 14,
      weapons: 5,
      leadership: 7,
      wall: 27,
      wallMax: 32,
      cards,
      enemies: [
        {
          name: "돌격 무리",
          distance: 1,
          need: 2,
          hp: 4,
          assigned: 2,
          ammo: 2,
        },
        { name: "배회자", distance: 2, need: 1, hp: 3, assigned: 0, ammo: 0 },
        {
          name: "침입 무리",
          distance: 3,
          need: 2,
          hp: 5,
          assigned: 0,
          ammo: 0,
        },
      ],
      horizon: { name: "큰 좀비 떼", need: 4, hp: 10 },
      orders: Array(10).fill(null),
      policyOrder: null,
      ownedPolicies: Object.keys(meta).map((type) => type + "Permit"),
      slotBonuses: Array(10).fill(0),
      eventChoice: null,
    };
  }

  function sum(items, value) {
    return items.reduce((total, item) => total + value(item), 0);
  }

  function nextSeed(seed) {
    return (Math.imul(1664525, seed) + 1013904223) >>> 0;
  }

  function taskDuration(type, ownedPolicies) {
    const duration = meta[type].duration;
    return duration > 1 && ownedPolicies.includes(type)
      ? duration - 1
      : duration;
  }

  function finishCrew(
    workers,
    soldiers,
    cardsAfter,
    enemiesAfter,
    losses,
    seed,
    ownedPoliciesAfter,
  ) {
    const workerPosts = [];
    const soldierPosts = [...enemiesAfter];
    for (const card of cardsAfter) {
      if (!card || card.ghost || !card.assigned) continue;
      const posts =
        meta[card.type].role === "worker" ? workerPosts : soldierPosts;
      posts.push(card);
    }
    // Each draw is from the remaining people, including those on assignments.
    for (let i = 0; i < losses && workers + soldiers > 0; i++) {
      seed = nextSeed(seed);
      let person = Math.floor((seed / 4294967296) * (workers + soldiers));
      const isWorker = person < workers;
      if (isWorker) workers--;
      else {
        person -= workers;
        soldiers--;
      }
      for (const post of isWorker ? workerPosts : soldierPosts) {
        if (person < post.assigned) {
          post.assigned--;
          if (post.locked) {
            post.locked = false;
            post.remaining = taskDuration(post.type, ownedPoliciesAfter);
          }
          break;
        }
        person -= post.assigned;
      }
    }
    return {
      workersAfter: workers,
      soldiersAfter: soldiers,
      freeWorkersAfter: workers - sum(workerPosts, (post) => post.assigned),
      freeSoldiersAfter: soldiers - sum(soldierPosts, (post) => post.assigned),
    };
  }

  function summaries(s) {
    const active = s.cards.filter(
      (card) => card && !card.ghost && card.assigned > 0,
    );
    const count = (type) => active.filter((card) => card.type === type).length;
    const freeWorkers =
      s.workers -
      active.filter((card) => meta[card.type].role === "worker").length;
    const freeSoldiers =
      s.soldiers - count("rescue") - sum(s.enemies, (enemy) => enemy.assigned);
    const producedFood =
      count("provision") * (s.ownedPolicies.includes("provision") ? 8 : 6);
    const producedAmmo =
      count("workshop") * (s.ownedPolicies.includes("workshop") ? 3 : 2);
    // An unopened episode takes its free choice when the player confirms the turn.
    // An explicit choice was already applied to the stock or to the expired slot.
    const pendingEpisodeAmmo = s.cards[workshopSlot]?.event ? 2 : 0;
    const reservedAmmo = sum(s.enemies, (enemy) => enemy.ammo);
    const ammoAfter =
      s.weapons + pendingEpisodeAmmo + producedAmmo - reservedAmmo;
    const repairPerCard = s.ownedPolicies.includes("repair") ? 7 : 5;
    const wallRepair = Math.min(
      s.wallMax - s.wall,
      count("repair") * repairPerCard,
    );
    const wallDamage = sum(
      s.enemies.filter((enemy) => enemy.distance === 1),
      (enemy) => enemy.hp - enemy.ammo,
    );
    const wallAfter = Math.max(0, s.wall + wallRepair - wallDamage);
    const casualtyChance =
      wallDamage > 0 ? (0.25 * (s.wallMax - wallAfter)) / s.wallMax : 0;
    // The first draw of the game's seed-42 generator keeps the preview repeatable.
    const seed = wallDamage > 0 ? nextSeed(42) : 42;
    const deaths = casualtyChance > seed / 4294967296 ? 1 : 0;
    const arrivals =
      2 *
      active.filter((card) => card.type === "rescue" && card.remaining === 1)
        .length;
    const meal = s.workers + s.soldiers + arrivals - deaths;
    const balanceAfterMeal = s.food + producedFood - meal;
    const starvation = Math.max(0, -balanceAfterMeal);
    let budget = Math.max(0, balanceAfterMeal);
    const replacements = [];
    for (const [i, card] of s.cards.entries()) {
      const expired = card && (card.ghost || (card.assigned && card.dur === 1));
      if (!expired || !card.auto || s.orders[i]) continue;
      if (!canBuy(s, card.type)) continue;
      const cost = meta[card.type].price;
      if (cost <= budget) {
        budget -= cost;
        replacements.push(i);
      }
    }
    const replacementCost = Math.max(0, balanceAfterMeal) - budget;
    const purchaseCost = sum(
      s.orders.filter(Boolean),
      (type) => meta[type].price,
    );
    const leadAfter =
      s.leadership + 3 - (s.policyOrder ? policies[s.policyOrder].cost : 0);
    let reason = "";
    if (ammoAfter < 0) reason = "생산 예정 무기보다 예약량이 많습니다.";
    else if (purchaseCost > budget)
      reason = "식사와 자동 구매 후 통조림이 부족합니다.";
    else if (leadAfter < 0) reason = "정책에 쓸 지도력이 부족합니다.";
    const ownedPoliciesAfter = s.policyOrder
      ? [...s.ownedPolicies, s.policyOrder]
      : s.ownedPolicies.slice();
    const { cardsAfter, slotBonusesAfter } = finishCards(
      s,
      replacements,
      ownedPoliciesAfter,
    );
    const enemiesAfter = s.enemies.map((enemy) => ({
      ...enemy,
      hp: enemy.hp - enemy.ammo,
      assigned: enemy.hp === enemy.ammo ? 0 : enemy.assigned,
      distance: Math.max(0, enemy.distance - 1),
    }));
    const graduates = active.filter(
      (card) => card.type === "training" && card.remaining === 1,
    ).length;
    return {
      ...finishCrew(
        s.workers + arrivals - graduates,
        s.soldiers + graduates,
        cardsAfter,
        enemiesAfter,
        deaths + starvation,
        seed,
        ownedPoliciesAfter,
      ),
      ownedPoliciesAfter,
      cardsAfter,
      slotBonusesAfter,
      enemiesAfter,
      freeWorkers,
      freeSoldiers,
      reservedAmmo,
      producedFood,
      producedAmmo,
      pendingEpisodeAmmo,
      arrivals,
      availableAmmo: Math.max(0, ammoAfter),
      stockAmmoFree: Math.max(0, s.weapons + pendingEpisodeAmmo - reservedAmmo),
      ammoDeficit: Math.max(0, -ammoAfter),
      meal,
      foodAfterMeal: Math.max(0, balanceAfterMeal),
      foodAfter: Math.max(0, budget - purchaseCost),
      ammoAfter,
      wallAfter,
      wallDamage,
      wallRepair,
      casualtyChance,
      deaths,
      starvation,
      leadAfter,
      replacementCost,
      replacements,
      purchaseCost,
      budgetBeforeOrders: budget,
      kills: s.enemies.filter((enemy) => enemy.hp === enemy.ammo).length,
      canSettle: !reason,
      reason,
    };
  }

  function assign(s, group, index, delta) {
    if (delta !== 1 && delta !== -1) return false;
    const totals = summaries(s);
    if (group === "enemy") {
      const enemy = s.enemies[index];
      if (
        !enemy ||
        enemy.assigned + delta < 0 ||
        enemy.assigned + delta > enemy.need
      )
        return false;
      if (delta > 0 && totals.freeSoldiers < 1) return false;
      enemy.assigned += delta;
      if (enemy.assigned < enemy.need) enemy.ammo = 0;
      return true;
    }
    const card = s.cards[index];
    if (group !== "card" || !card || card.ghost || card.locked) return false;
    if (card.assigned + delta < 0 || card.assigned + delta > 1) return false;
    const available =
      meta[card.type].role === "soldier"
        ? totals.freeSoldiers
        : totals.freeWorkers;
    if (delta > 0 && available < 1) return false;
    card.assigned += delta;
    card.remaining = taskDuration(card.type, s.ownedPolicies);
    return true;
  }

  function arm(s, index, delta) {
    if (delta !== 1 && delta !== -1) return false;
    const enemy = s.enemies[index];
    if (
      !enemy ||
      enemy.assigned !== enemy.need ||
      enemy.ammo + delta < 0 ||
      enemy.ammo + delta > enemy.hp
    )
      return false;
    if (delta > 0 && summaries(s).availableAmmo < 1) return false;
    enemy.ammo += delta;
    return true;
  }

  function setAuto(s, index, enabled) {
    const card = s.cards[index];
    if (!card || typeof enabled !== "boolean") return false;
    card.auto = enabled;
    if (enabled && card.ghost) s.orders[index] = null;
    return true;
  }

  function canBuy(s, type) {
    return s.ownedPolicies.includes(type + "Permit");
  }

  function purchase(s, index, type) {
    if (!Number.isInteger(index) || index < 0 || index >= s.cards.length)
      return false;
    const card = s.cards[index];
    if (card && !card.ghost) return false;
    if (type === null) {
      s.orders[index] = null;
      return true;
    }
    if (
      !Object.hasOwn(meta, type) ||
      !canBuy(s, type) ||
      (card && card.type !== type)
    )
      return false;
    const previous = s.orders[index];
    s.orders[index] = type;
    // A manual order for a ghost reserves a single card at the end of the turn.
    const totals = summaries(s);
    if (totals.purchaseCost > totals.budgetBeforeOrders) {
      s.orders[index] = previous;
      return false;
    }
    return true;
  }

  function policyStatus(s, id) {
    if (!Object.hasOwn(policies, id)) return "locked";
    const node = policies[id];
    if (s.ownedPolicies.includes(id)) return "owned";
    if (node.requires && !s.ownedPolicies.includes(node.requires))
      return "locked";
    if (s.policyOrder === id) return "reserved";
    return s.leadership + 3 >= node.cost ? "available" : "unaffordable";
  }

  function policy(s, id) {
    if (id === null || (s.policyOrder !== null && id === s.policyOrder)) {
      s.policyOrder = null;
      return true;
    }
    if (policyStatus(s, id) !== "available") return false;
    s.policyOrder = id;
    return true;
  }

  function episode(s, choice) {
    const card = s.cards[workshopSlot];
    if (s.eventChoice || !card?.event || !Object.hasOwn(episodeCosts, choice))
      return false;
    const cost = episodeCosts[choice];
    if (s.leadership < cost) return false;
    s.leadership -= cost;
    if (choice === "basic") s.weapons += 2;
    if (choice === "transfer") s.slotBonuses[workshopSlot] += 2;
    if (choice === "restore") {
      card.dur = 2;
      card.ghost = false;
      // A repair preserves the same workshop. Even a queued manual purchase is redundant.
      s.orders[workshopSlot] = null;
    }
    card.event = false;
    s.eventChoice = choice;
    if (s.policyOrder && policies[s.policyOrder].cost > s.leadership + 3)
      s.policyOrder = null;
    return true;
  }

  function finishCards(s, replacements, ownedPoliciesAfter) {
    const slotBonusesAfter = s.slotBonuses.slice();
    const cardsAfter = s.cards.map((card, index) => {
      let next = card ? { ...card, event: false } : null;
      if (next?.assigned && !next.ghost) {
        next.dur -= 1;
        const duration = meta[next.type].duration;
        if (duration > 1) {
          next.remaining -= 1;
          next.locked = next.remaining > 0;
          if (!next.locked) {
            next.assigned = 0;
            next.remaining = duration;
          }
        }
      }
      const type =
        s.orders[index] || (replacements.includes(index) && next.type);
      if (type) {
        // Only the new workshop at this index consumes its reserved parts.
        const slotBonus = type === "workshop" ? slotBonusesAfter[index] : 0;
        const permanentBonus = s.ownedPolicies.includes(type + "Durability")
          ? 2
          : 0;
        const maxDur = meta[type].maxDur + permanentBonus + slotBonus;
        const replacement = business(
          type,
          maxDur,
          next?.assigned || 0,
          next?.auto ?? true,
        );
        replacement.maxDur = maxDur;
        if (next?.locked) {
          replacement.locked = true;
          replacement.remaining = next.remaining;
        }
        if (slotBonus) slotBonusesAfter[index] = 0;
        next = replacement;
      }
      if (!next) return null;
      if (next.dur === 0) {
        next.ghost = true;
        next.assigned = 0;
        next.locked = false;
      } else if (s.policyOrder === next.type + "Durability") {
        next.dur += 2;
        next.maxDur += 2;
      }
      if (!next.locked && !next.ghost) {
        next.remaining = taskDuration(next.type, ownedPoliciesAfter);
      }
      return next;
    });
    return { cardsAfter, slotBonusesAfter };
  }

  function settle(s) {
    const totals = summaries(s);
    if (!totals.canSettle) return null;
    return {
      ...totals,
      workshopYieldAfter: totals.ownedPoliciesAfter.includes("workshop")
        ? 3
        : 2,
      turn: s.turn,
      wallBefore: s.wall,
      foodBefore: s.food,
      ammoBefore: s.weapons,
      leadBefore: s.leadership,
      policy: s.policyOrder,
      eventChoice: s.eventChoice || "basic",
      orders: s.orders.slice(),
    };
  }

  window.BoardModel = {
    meta,
    policies,
    policyStatus,
    initial,
    summaries,
    assign,
    arm,
    setAuto,
    purchase,
    policy,
    episode,
    settle,
  };
})();
