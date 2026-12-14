const API_URL = "/api";
let currentUser = null;
let currentProfileId = null;
let chartInstance = null;
let heroesMap = {};

document.addEventListener("DOMContentLoaded", loadHeroesDictionary);

async function loadHeroesDictionary() {
    try {
        const heroesUrl = "https://api.opendota.com/api/heroes";
        const res = await fetch(heroesUrl);
        if (!res.ok) return;
        const heroes = await res.json();

        heroes.sort((a, b) => a.localized_name.localeCompare(b.localized_name));

        const heroSelect = document.getElementById("filter-hero");
        heroes.forEach(h => {
            heroesMap[h.id] = h.localized_name;
            const option = document.createElement("option");
            option.value = h.id;
            option.textContent = h.localized_name;
            heroSelect.appendChild(option);
        });

        if (currentProfileId) {
            loadDashboard();
        }
    } catch (e) {
        console.error(e);
    }
}

async function login() {
    const login = document.getElementById("login-input").value;
    const password = document.getElementById("password-input").value;
    const res = await fetch(`${API_URL}/auth/login`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ login, password })
    });
    if (!res.ok) {
        document.getElementById("auth-error").innerText = "Ошибка авторизации";
        return;
    }
    currentUser = await res.json();
    document.getElementById("auth-error").innerText = "";

    if (currentUser.profile) {
        currentProfileId = currentUser.profile.profileId;
        document.getElementById("profile-name").innerText = currentUser.profile.personaName;
        document.getElementById("profile-rank").innerText = currentUser.profile.rankTier ?? "Нет";
    } else {
        currentProfileId = null;
        document.getElementById("profile-name").innerText = "Не привязан";
        document.getElementById("profile-rank").innerText = "-";
    }

    openDashboard();
}

async function register() {
    const login = document.getElementById("login-input").value;
    const password = document.getElementById("password-input").value;
    const res = await fetch(`${API_URL}/auth/register`, {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({ login, password })
    });
    if (!res.ok) {
        document.getElementById("auth-error").innerText = "Ошибка регистрации";
        return;
    }
    currentUser = await res.json();
    currentProfileId = null;
    document.getElementById("auth-error").innerText = "";
    openDashboard();
}

function enterAsGuest() {
    currentUser = { userId: 0, login: "Гость", role: "Guest" };
    currentProfileId = null;
    openDashboard();
}

function openDashboard() {
    document.getElementById("auth-screen").classList.add("hidden");
    document.getElementById("dashboard-screen").classList.remove("hidden");

    const isAdmin = currentUser && currentUser.role === "Admin";
    if (isAdmin) {
        document.getElementById("admin-panel").classList.remove("hidden");
        document.getElementById("admin-col-header").classList.remove("hidden");
        loadAdminUsers();
    } else {
        document.getElementById("admin-panel").classList.add("hidden");
        document.getElementById("admin-col-header").classList.add("hidden");
    }

    if (currentProfileId) {
        loadDashboard();
    }
}

function logout() {
    currentUser = null;
    currentProfileId = null;
    document.getElementById("profile-name").innerText = "Не привязан";
    document.getElementById("profile-rank").innerText = "-";
    document.getElementById("matches-body").innerHTML = "";
    document.getElementById("kpi-winrate").innerText = "0%";
    document.getElementById("kpi-total").innerText = "0";
    document.getElementById("kpi-kda").innerText = "0 / 0 / 0";
    document.getElementById("kpi-gpm").innerText = "0 / 0";
    if (chartInstance) chartInstance.destroy();

    document.getElementById("dashboard-screen").classList.add("hidden");
    document.getElementById("auth-screen").classList.remove("hidden");
}

async function bindProfile() {
    if (!currentUser || currentUser.userId === 0) {
        alert("Гости не могут привязывать профиль. Войдите в аккаунт.");
        return;
    }
    const dotaId = prompt("Введите ваш Steam32 / Dota 2 Account ID (например, 105248644):");
    if (!dotaId) return;

    const res = await fetch(`${API_URL}/stats/sync/${currentUser.userId}/${dotaId}`, { method: "POST" });
    if (!res.ok) {
        alert("Не удалось загрузить профиль из OpenDota API.");
        return;
    }
    const profile = await res.json();
    currentProfileId = profile.profileId;
    document.getElementById("profile-name").innerText = profile.personaName;
    document.getElementById("profile-rank").innerText = profile.rankTier ?? "Нет";
    loadDashboard();
}

function resetFilters() {
    document.getElementById("filter-hero").value = "";
    document.getElementById("filter-outcome").value = "";
    document.getElementById("filter-sort").value = "match_desc";
    loadDashboard();
}

async function loadDashboard() {
    if (!currentProfileId) return;
    const heroId = document.getElementById("filter-hero").value;
    const isWin = document.getElementById("filter-outcome").value;
    const sortBy = document.getElementById("filter-sort").value;

    const params = new URLSearchParams();
    if (heroId) params.append("heroId", heroId);
    if (isWin) params.append("isWin", isWin);
    if (sortBy) params.append("sortBy", sortBy);

    const res = await fetch(`${API_URL}/stats/dashboard/${currentProfileId}?${params}`);
    const data = await res.json();

    document.getElementById("kpi-winrate").innerText = `${data.summary.winrate}%`;
    document.getElementById("kpi-total").innerText = data.summary.totalMatches;
    document.getElementById("kpi-kda").innerText = `${data.summary.avgKills} / ${data.summary.avgDeaths} / ${data.summary.avgAssists}`;
    document.getElementById("kpi-gpm").innerText = `${data.summary.avgGpm} / ${data.summary.avgXpm}`;

    renderTable(data.matches);
    renderChart(data.matches);
}

function renderTable(matches) {
    const tbody = document.getElementById("matches-body");
    const isAdmin = currentUser && currentUser.role === "Admin";

    tbody.innerHTML = matches.map(m => {
        const heroName = heroesMap[m.heroId] || `Hero #${m.heroId}`;
        return `
            <tr>
                <td>${m.matchId}</td>
                <td>${heroName}</td>
                <td>${m.kills} / ${m.deaths} / ${m.assists}</td>
                <td>${m.gpm} / ${m.xpm}</td>
                <td class="${m.isWin ? 'win' : 'loss'}">${m.isWin ? 'Победа' : 'Поражение'}</td>
                ${isAdmin ? `<td><button class="secondary" onclick="deleteMatch(${m.statsId})">Удалить</button></td>` : ''}
            </tr>
        `;
    }).join("");
}

function renderChart(matches) {
    if (typeof Chart === "undefined") return;
    const ctx = document.getElementById("progressChart").getContext("2d");
    const recentMatches = [...matches].slice(0, 30).reverse();
    if (chartInstance) chartInstance.destroy();

    chartInstance = new Chart(ctx, {
        type: "line",
        data: {
            labels: recentMatches.map(m => m.matchId),
            datasets: [
                { label: "GPM", data: recentMatches.map(m => m.gpm), borderColor: "#2b6cb0", tension: 0.2 },
                { label: "XPM", data: recentMatches.map(m => m.xpm), borderColor: "#38a169", tension: 0.2 }
            ]
        }
    });
}

async function loadAdminUsers() {
    const res = await fetch(`${API_URL}/stats/admin/users`);
    const users = await res.json();
    const tbody = document.getElementById("admin-users-body");

    tbody.innerHTML = users.map(u => `
        <tr>
            <td>${u.userId}</td>
            <td>${u.login}</td>
            <td>${u.role}</td>
            <td>${new Date(u.createdAt).toLocaleDateString()}</td>
            <td>
                ${u.userId !== currentUser.userId ? `<button class="secondary" onclick="deleteUser(${u.userId})">Удалить</button>` : 'Текущий'}
            </td>
        </tr>
    `).join("");
}

async function deleteUser(userId) {
    if (!confirm("Удалить этого пользователя?")) return;
    await fetch(`${API_URL}/stats/admin/users/${userId}`, { method: "DELETE" });
    loadAdminUsers();
}

async function deleteMatch(statsId) {
    if (!confirm("Удалить запись этого матча?")) return;
    await fetch(`${API_URL}/stats/matches/${statsId}`, { method: "DELETE" });
    loadDashboard();
}
