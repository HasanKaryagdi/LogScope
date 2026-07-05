import React, { useEffect, useMemo, useState } from "react";
import { createRoot } from "react-dom/client";
import {
  Activity,
  AlertTriangle,
  Database,
  Gauge,
  RadioTower,
  RefreshCcw,
  Search,
  ShieldCheck,
  Siren,
  Waypoints
} from "lucide-react";
import "./styles.css";

type LogEntry = {
  id: number;
  timestamp: string;
  level: string;
  service: string;
  message: string;
  transactionId: string | null;
  userId: string | null;
  correlationId: string;
  environment: string;
  rawJson: string;
};

type Bucket = {
  name: string;
  count: number;
};

type ServiceHealth = {
  service: string;
  total: number;
  warnings: number;
  errors: number;
  critical: number;
  errorRatePercent: number;
  status: "healthy" | "watch" | "degraded" | "critical";
};

type Summary = {
  totals: {
    total: number;
    lastFiveMinutes: number;
    highSeverity: number;
    criticalCount: number;
    warningCount: number;
    activeServices: number;
    errorRatePercent: number;
  };
  byLevel: Bucket[];
  byService: Bucket[];
  byEnvironment: Bucket[];
  serviceHealth: ServiceHealth[];
};

const apiBaseUrl = import.meta.env.VITE_API_BASE_URL ?? "http://localhost:5080";
const services = ["", "payment-service", "wallet-service", "auth-service", "card-service", "notification-service"];
const levels = ["", "INFO", "WARN", "ERROR", "CRITICAL"];
const environments = ["", "sandbox", "staging", "development"];

function App() {
  const [logs, setLogs] = useState<LogEntry[]>([]);
  const [summary, setSummary] = useState<Summary | null>(null);
  const [service, setService] = useState("");
  const [level, setLevel] = useState("");
  const [environment, setEnvironment] = useState("");
  const [query, setQuery] = useState("");
  const [isLoading, setIsLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [lastUpdated, setLastUpdated] = useState<Date | null>(null);

  const filteredLogs = useMemo(() => {
    const normalized = query.trim().toLowerCase();
    if (!normalized) return logs;

    return logs.filter((log) =>
      [log.message, log.transactionId, log.userId, log.correlationId, log.rawJson]
        .filter(Boolean)
        .some((value) => value!.toLowerCase().includes(normalized))
    );
  }, [logs, query]);

  const criticalLogs = useMemo(
    () => logs.filter((log) => log.level === "CRITICAL" || log.level === "ERROR").slice(0, 6),
    [logs]
  );

  const systemStatus = useMemo(() => {
    if (!summary || summary.totals.total === 0) return "warming";
    if (summary.totals.criticalCount > 0) return "critical";
    if (summary.totals.errorRatePercent >= 15) return "degraded";
    if (summary.totals.warningCount >= 8) return "watch";
    return "healthy";
  }, [summary]);

  async function loadData() {
    setIsLoading(true);
    setError(null);

    const params = new URLSearchParams({ take: "180" });
    if (service) params.set("service", service);
    if (level) params.set("level", level);
    if (environment) params.set("environment", environment);

    try {
      const [logsResponse, summaryResponse] = await Promise.all([
        fetch(`${apiBaseUrl}/api/logs?${params.toString()}`),
        fetch(`${apiBaseUrl}/api/logs/summary`)
      ]);

      if (!logsResponse.ok || !summaryResponse.ok) {
        throw new Error("API returned an unsuccessful response.");
      }

      setLogs(await logsResponse.json());
      setSummary(await summaryResponse.json());
      setLastUpdated(new Date());
    } catch (requestError) {
      setError(requestError instanceof Error ? requestError.message : "Could not load logs.");
    } finally {
      setIsLoading(false);
    }
  }

  useEffect(() => {
    void loadData();
  }, [service, level, environment]);

  useEffect(() => {
    const timer = window.setInterval(() => void loadData(), 8000);
    return () => window.clearInterval(timer);
  }, [service, level, environment]);

  return (
    <main className="shell">
      <header className="topbar">
        <div>
          <p className="eyebrow">Synthetic fintech observability</p>
          <h1>LogScope</h1>
        </div>
        <div className="topActions">
          <span className={`statusPill ${systemStatus}`}>{systemStatus}</span>
          <button className="iconButton" onClick={() => void loadData()} title="Refresh logs" aria-label="Refresh logs">
            <RefreshCcw size={18} />
          </button>
        </div>
      </header>

      <section className="notice">
        <ShieldCheck size={18} />
        <span>Fake-data sandbox only. No production integrations are configured.</span>
      </section>

      <section className="metrics" aria-label="Log summary">
        <Metric icon={<Database size={18} />} label="Total logs" value={summary?.totals.total ?? 0} />
        <Metric icon={<Activity size={18} />} label="Last 5 minutes" value={summary?.totals.lastFiveMinutes ?? 0} />
        <Metric icon={<AlertTriangle size={18} />} label="High severity" value={summary?.totals.highSeverity ?? 0} tone="danger" />
        <Metric icon={<Gauge size={18} />} label="Error rate" value={`${summary?.totals.errorRatePercent ?? 0}%`} tone="warning" />
        <Metric icon={<RadioTower size={18} />} label="Active services" value={summary?.totals.activeServices ?? 0} />
      </section>

      <section className="controls" aria-label="Log filters">
        <label>
          Service
          <select value={service} onChange={(event) => setService(event.target.value)}>
            {services.map((item) => <option key={item} value={item}>{item || "All services"}</option>)}
          </select>
        </label>
        <label>
          Level
          <select value={level} onChange={(event) => setLevel(event.target.value)}>
            {levels.map((item) => <option key={item} value={item}>{item || "All levels"}</option>)}
          </select>
        </label>
        <label>
          Environment
          <select value={environment} onChange={(event) => setEnvironment(event.target.value)}>
            {environments.map((item) => <option key={item} value={item}>{item || "All environments"}</option>)}
          </select>
        </label>
        <label className="search">
          Search
          <span>
            <Search size={16} />
            <input value={query} onChange={(event) => setQuery(event.target.value)} placeholder="transaction, user, correlation..." />
          </span>
        </label>
      </section>

      <section className="healthPanel">
        <div className="panelHeader compact">
          <h2>Service Health</h2>
          <span>{lastUpdated ? `Updated ${lastUpdated.toLocaleTimeString()}` : "Waiting for data"}</span>
        </div>
        <div className="healthGrid">
          {(summary?.serviceHealth ?? []).map((item) => <ServiceHealthCard key={item.service} item={item} />)}
        </div>
      </section>

      <section className="dashboardGrid">
        <Distribution title="Levels" items={summary?.byLevel ?? []} />
        <Distribution title="Services" items={summary?.byService ?? []} />
        <CriticalEvents logs={criticalLogs} onTrace={setQuery} />
      </section>

      <section className="logPanel">
        <div className="panelHeader">
          <h2>Recent Logs</h2>
          <span>{isLoading ? "Loading..." : `${filteredLogs.length} shown`}</span>
        </div>
        {error ? <div className="error">{error}</div> : <LogTable logs={filteredLogs} onTrace={setQuery} />}
      </section>
    </main>
  );
}

function Metric({
  icon,
  label,
  value,
  tone
}: {
  icon: React.ReactNode;
  label: string;
  value: number | string;
  tone?: "danger" | "warning";
}) {
  const displayValue = typeof value === "number" ? value.toLocaleString() : value;

  return (
    <article className={`metric ${tone ?? ""}`}>
      <div className="metricIcon">{icon}</div>
      <div>
        <span>{label}</span>
        <strong>{displayValue}</strong>
      </div>
    </article>
  );
}

function ServiceHealthCard({ item }: { item: ServiceHealth }) {
  return (
    <article className={`healthCard ${item.status}`}>
      <div>
        <strong>{item.service}</strong>
        <span>{item.total.toLocaleString()} logs in the last 15 minutes</span>
      </div>
      <span className={`statusPill ${item.status}`}>{item.status}</span>
      <dl>
        <div><dt>Warn</dt><dd>{item.warnings}</dd></div>
        <div><dt>Error</dt><dd>{item.errors}</dd></div>
        <div><dt>Critical</dt><dd>{item.critical}</dd></div>
        <div><dt>Rate</dt><dd>{item.errorRatePercent}%</dd></div>
      </dl>
    </article>
  );
}

function Distribution({ title, items }: { title: string; items: Bucket[] }) {
  const max = Math.max(...items.map((item) => item.count), 1);

  return (
    <article className="distribution">
      <h2>{title}</h2>
      <div className="bars">
        {items.map((item) => (
          <div className="barRow" key={item.name}>
            <span>{item.name}</span>
            <div className="barTrack">
              <div className="barFill" style={{ width: `${(item.count / max) * 100}%` }} />
            </div>
            <strong>{item.count}</strong>
          </div>
        ))}
      </div>
    </article>
  );
}

function CriticalEvents({ logs, onTrace }: { logs: LogEntry[]; onTrace: (correlationId: string) => void }) {
  return (
    <article className="criticalPanel">
      <h2><Siren size={16} /> Critical Stream</h2>
      <div className="criticalList">
        {logs.length === 0 ? <span className="emptyState">No high-severity logs yet.</span> : null}
        {logs.map((log) => (
          <button key={log.id} className="criticalItem" onClick={() => onTrace(log.correlationId)}>
            <span className={`level ${log.level.toLowerCase()}`}>{log.level}</span>
            <strong>{log.service}</strong>
            <span>{log.message}</span>
          </button>
        ))}
      </div>
    </article>
  );
}

function LogTable({ logs, onTrace }: { logs: LogEntry[]; onTrace: (correlationId: string) => void }) {
  return (
    <div className="tableWrap">
      <table>
        <thead>
          <tr>
            <th>Time</th>
            <th>Level</th>
            <th>Service</th>
            <th>Message</th>
            <th>Transaction</th>
            <th>User</th>
            <th>Correlation</th>
            <th>Trace</th>
            <th>Raw JSON</th>
          </tr>
        </thead>
        <tbody>
          {logs.map((log) => (
            <tr key={log.id}>
              <td>{new Date(log.timestamp).toLocaleTimeString()}</td>
              <td><span className={`level ${log.level.toLowerCase()}`}>{log.level}</span></td>
              <td>{log.service}</td>
              <td>{log.message}</td>
              <td>{log.transactionId}</td>
              <td>{log.userId}</td>
              <td className="mono">{log.correlationId}</td>
              <td>
                <button className="traceButton" onClick={() => onTrace(log.correlationId)} title="Filter by correlation id">
                  <Waypoints size={15} />
                </button>
              </td>
              <td>
                <details>
                  <summary>View</summary>
                  <pre>{formatJson(log.rawJson)}</pre>
                </details>
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  );
}

function formatJson(value: string) {
  try {
    return JSON.stringify(JSON.parse(value), null, 2);
  } catch {
    return value;
  }
}

createRoot(document.getElementById("root")!).render(<App />);
