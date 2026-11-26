// The page reads the same public API any consumer would. There is no privileged path to the data,
// which means the page also serves as proof that the API is sufficient on its own.

// Dormant first because it is the state most likely to need action, then Unknown because an
// unanswered question is worth more attention than a settled one. Not a ranking of repositories.
const STATUS_ORDER = ['Dormant', 'Unknown', 'Active'];

const state = { status: null, expanded: null, teams: [] };

const formatDate = (value) => (value ? new Date(value).toLocaleDateString() : null);

const el = (id) => document.getElementById(id);

const escapeHtml = (value) =>
  String(value ?? '').replace(/[&<>"']/g, (character) =>
    ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' })[character]);

async function getJson(url) {
  const response = await fetch(url, { headers: { accept: 'application/json' } });

  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    throw new Error(problem?.detail ?? problem?.title ?? `${response.status} ${response.statusText}`);
  }

  return response.json();
}

function showBanner(text, isError) {
  const banner = el('banner');
  banner.textContent = text ?? '';
  banner.className = isError ? 'banner error' : 'banner';
  banner.hidden = !text;
}

function renderProvenance(provenance) {
  const entries = [
    ['Data source', provenance.dataSource],
    ['Collected', new Date(provenance.collectedAt).toLocaleString()],
    ['Run', provenance.collectionRunId.slice(0, 8)],
    ['Repositories', provenance.repositoriesCollected],
    ['Failed to collect', provenance.repositoriesFailed],
    ['Team mapping', provenance.teamMappingAvailable
      ? `${provenance.teamMappingSource ?? 'imported'} · ${provenance.peopleMapped} people`
        + ` · ${formatDate(provenance.teamMappingImportedAt) ?? 'date unknown'}`
      : 'none imported']
  ];

  el('provenance').innerHTML = entries
    .map(([term, value]) => `<div><dt>${term}</dt><dd>${escapeHtml(value)}</dd></div>`)
    .join('');

  let rules = `A repository counts as Active if it received at least one commit in the last `
    + `${provenance.activityWindowDays} days. Ownership is inferred from the team of the most `
    + `frequent approvers across the last ${provenance.approvalsConsidered} pull requests — a `
    + `longer reach than the activity window on purpose, so that a dormant repository still has `
    + `somebody to tell.`;

  // Said out loud rather than left to be inferred from a thinner table.
  if (!provenance.teamMappingAvailable) {
    rules += ' No user-to-team mapping had been imported when this run went out, so ownership is '
      + 'unknown throughout. Maintenance verdicts are unaffected, because they rest on commits.';
  } else {
    rules += ' A mapping is only as current as the last file somebody uploaded, which is why the '
      + 'import it came from is named above and beside every inferred owner.';
  }

  el('rules').textContent = rules;
}

function renderSummary(summary) {
  const chips = [['All', null, summary.repositoriesTotal]];

  for (const status of STATUS_ORDER) {
    chips.push([status, status, summary.byMaintenanceStatus[status] ?? 0]);
  }

  chips.push([`Unowned`, 'unowned', summary.unowned]);

  el('summary').innerHTML = chips
    .map(([label, value, count]) => `
      <button class="chip" type="button" data-filter="${value ?? ''}"
              aria-pressed="${(state.status ?? '') === (value ?? '')}">
        <span class="count">${count}</span><span class="label">${escapeHtml(label)}</span>
      </button>`)
    .join('');

  for (const chip of el('summary').querySelectorAll('.chip')) {
    chip.addEventListener('click', () => {
      const chosen = chip.dataset.filter || null;
      state.status = state.status === chosen ? null : chosen;
      state.expanded = null;
      void load();
    });
  }
}

function ownerCell(repository) {
  if (repository.ownerTeamName) {
    const declared = repository.ownership.source === 'Declared'
      ? '<span class="tag">declared</span>'
      : '';

    return `${escapeHtml(repository.ownerTeamName)}${declared}`;
  }

  return repository.ownership.source === 'DirectoryUnavailable'
    ? '<span class="absent">unknown</span>'
    : '<span class="absent">none</span><span class="tag unowned">unowned</span>';
}

function productionCell(repository) {
  const labels = {
    ReachesProduction: 'reaches production',
    DoesNotReachProduction: 'non-production only',
    NoEnvironmentFound: 'no deployment found',
    Unknown: 'unknown'
  };

  return `<span class="absent">${labels[repository.productionReach] ?? repository.productionReach}</span>`;
}

function evidenceRow(repository) {
  const environments = repository.production.environments.length === 0
    ? ''
    : `<ul>${repository.production.environments
        .map((environment) =>
          `<li>${escapeHtml(environment.name)} — ${escapeHtml(environment.criticality)}</li>`)
        .join('')}</ul>`;

  const approvals = repository.ownership.byTeam.length === 0
    ? ''
    : `<ul>${repository.ownership.byTeam
        .map((team) =>
          `<li>${escapeHtml(team.teamName)}: ${team.approvalCount} approval(s)</li>`)
        .join('')}</ul>`;

  const teamOptions = state.teams
    .map((team) => `<option value="${escapeHtml(team.id)}">${escapeHtml(team.name)}</option>`)
    .join('');

  return `
    <tr class="evidence">
      <td colspan="5">
        <div class="evidence-grid">
          <div>
            <h3>Maintenance</h3>
            <p>${escapeHtml(repository.maintenance.explanation)}</p>
          </div>
          <div>
            <h3>Ownership</h3>
            <p>${escapeHtml(repository.ownership.explanation)}</p>
            ${approvals}
          </div>
          <div>
            <h3>Production reach</h3>
            <p>${escapeHtml(repository.production.explanation)}</p>
            ${environments}
          </div>
        </div>
        <form class="declare" data-repository="${escapeHtml(repository.repositoryId)}">
          <h3>Have we got the owner wrong?</h3>
          <select name="team" required>
            <option value="">Select the owning team…</option>
            ${teamOptions}
          </select>
          <input name="declaredBy" type="email" required placeholder="your email address" />
          <input name="reason" type="text" required minlength="10"
                 placeholder="why — e.g. transferred to us in the October reorganisation" />
          <button type="submit">Set the owner</button>
        </form>
      </td>
    </tr>`;
}

function renderRows(repositories) {
  const body = el('rows');

  if (repositories.length === 0) {
    body.innerHTML = '<tr><td colspan="5" class="absent">No repositories match this filter.</td></tr>';
    return;
  }

  const grouped = new Map(STATUS_ORDER.map((status) => [status, []]));

  for (const repository of repositories) {
    if (!grouped.has(repository.maintenanceStatus)) {
      grouped.set(repository.maintenanceStatus, []);
    }
    grouped.get(repository.maintenanceStatus).push(repository);
  }

  const rows = [];

  for (const [status, group] of grouped) {
    if (group.length === 0) continue;

    group.sort((left, right) => left.name.localeCompare(right.name));
    rows.push(`<tr class="group-head"><td colspan="5">${status} · ${group.length}</td></tr>`);

    for (const repository of group) {
      const selected = state.expanded === repository.repositoryId;

      rows.push(`
        <tr data-repository="${escapeHtml(repository.repositoryId)}" class="${selected ? 'selected' : ''}"
            tabindex="0" role="button" aria-expanded="${selected}">
          <td>${escapeHtml(repository.name)}</td>
          <td>${escapeHtml(repository.project)}</td>
          <td><span class="pill ${repository.maintenanceStatus}">${repository.maintenanceStatus}</span></td>
          <td>${ownerCell(repository)}</td>
          <td>${productionCell(repository)}</td>
        </tr>`);

      if (selected) {
        rows.push(evidenceRow(repository));
      }
    }
  }

  body.innerHTML = rows.join('');
  wireRows();
}

function wireRows() {
  for (const row of el('rows').querySelectorAll('tr[data-repository]')) {
    const toggle = () => {
      const id = row.dataset.repository;
      state.expanded = state.expanded === id ? null : id;
      void load();
    };

    row.addEventListener('click', toggle);
    row.addEventListener('keydown', (event) => {
      if (event.key === 'Enter' || event.key === ' ') {
        event.preventDefault();
        toggle();
      }
    });
  }

  for (const form of el('rows').querySelectorAll('form.declare')) {
    // Stop a click inside the form from collapsing the row it lives in.
    form.addEventListener('click', (event) => event.stopPropagation());

    form.addEventListener('submit', async (event) => {
      event.preventDefault();

      const data = new FormData(form);
      const team = state.teams.find((candidate) => candidate.id === data.get('team'));

      if (!team) return;

      const response = await fetch(`/api/repositories/${form.dataset.repository}/owner`, {
        method: 'POST',
        headers: { 'content-type': 'application/json', accept: 'application/json' },
        body: JSON.stringify({
          teamId: team.id,
          teamName: team.name,
          declaredBy: data.get('declaredBy'),
          reason: data.get('reason')
        })
      });

      if (!response.ok) {
        showBanner('That correction was rejected. A reason of at least ten characters is required.', true);
        return;
      }

      // A correction records an input rather than a verdict, so the estate is swept again to apply
      // it. On a real estate this would wait for the nightly run instead.
      await fetch('/api/runs', { method: 'POST', headers: { accept: 'application/json' } });
      await load();
    });
  }
}

// The imported mapping is the list of teams somebody can be corrected to. Falling back to the
// teams already seen owning something keeps the override usable before anything is imported,
// while still correcting an attribution rather than inventing an organisation chart.
async function loadTeams(repositories) {
  try {
    const mapping = await getJson('/api/team-mapping');

    if (mapping.teams.length > 0) {
      return mapping.teams.map((team) => ({ id: team.teamId, name: team.teamName }));
    }
  } catch {
    // The mapping endpoint is not essential to reading the page.
  }

  return collectTeams(repositories);
}

function collectTeams(repositories) {
  const teams = new Map();

  for (const repository of repositories) {
    if (repository.ownerTeamId) {
      teams.set(repository.ownerTeamId, repository.ownerTeamName);
    }

    for (const team of repository.ownership.byTeam) {
      teams.set(team.teamId, team.teamName);
    }
  }

  return [...teams].map(([id, name]) => ({ id, name })).sort((a, b) => a.name.localeCompare(b.name));
}

async function load() {
  try {
    const query = new URLSearchParams();

    if (state.status === 'unowned') {
      query.set('unowned', 'true');
    } else if (state.status) {
      query.set('status', state.status);
    }

    const estate = await getJson(`/api/estate?${query}`);

    // The summary describes the whole estate, so the counts stay still while filters are clicked.
    const whole = state.status
      ? await getJson('/api/estate')
      : estate;

    state.teams = await loadTeams(whole.repositories);

    showBanner(
      estate.provenance.isMockData
        ? 'Mock data. Every figure below comes from a deterministic in-memory fixture of 13 '
          + 'repositories, not from a live Azure DevOps organisation.'
        : null,
      false);

    renderProvenance(estate.provenance);
    renderSummary(whole.summary);
    renderRows(estate.repositories);
  } catch (error) {
    showBanner(`Could not load the estate: ${error.message}`, true);
    el('rows').innerHTML =
      '<tr><td colspan="5" class="absent">Nothing collected yet. Try “Sweep now”.</td></tr>';
  }
}

el('mapping').addEventListener('submit', async (event) => {
  event.preventDefault();

  const input = el('mapping-file');

  if (!input.files?.length) return;

  const body = new FormData();
  body.append('file', input.files[0]);

  const response = await fetch('/api/team-mapping', { method: 'POST', body });

  const status = el('mapping-status');

  if (!response.ok) {
    const problem = await response.json().catch(() => null);
    const errors = Object.values(problem?.errors ?? {}).flat();

    // Every problem at once: the file is rejected whole, so fixing one line at a time would mean
    // one upload per mistake. Reported here rather than in the banner, which carries the standing
    // notice that the data is mocked and must not be replaced by a transient message.
    status.className = 'note error';
    status.textContent =
      `Rejected, and nothing was changed. ${errors.join(' ') || problem?.detail || ''}`;
    return;
  }

  const result = await response.json();

  // A new mapping changes who owns what, and ownership is decided at sweep time, so the estate is
  // swept again rather than left showing yesterday's attribution.
  await fetch('/api/runs', { method: 'POST', headers: { accept: 'application/json' } });
  await load();

  status.className = 'note';
  status.textContent =
    `Imported ${result.peopleImported} person(s) across ${result.teamsImported} team(s), and swept `
      + 'the estate again so the new mapping is applied.';

  input.value = '';
});

el('sweep').addEventListener('click', async () => {
  const button = el('sweep');
  button.disabled = true;
  button.textContent = 'Sweeping…';

  try {
    await fetch('/api/runs', { method: 'POST', headers: { accept: 'application/json' } });
    await load();
  } finally {
    button.disabled = false;
    button.textContent = 'Sweep now';
  }
});

void load();
