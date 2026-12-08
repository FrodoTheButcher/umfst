import React, { useMemo, useState } from "react";
import { createRoot } from "react-dom/client";
import "./styles.css";

const api = async (path, options = {}) => {
  const response = await fetch(`/api${path}`, options);
  const text = await response.text();
  let body;

  try {
    body = text ? JSON.parse(text) : null;
  } catch {
    body = text;
  }

  if (!response.ok) {
    const message = body?.error || body?.detail || `Request failed with status ${response.status}`;
    throw new Error(message);
  }

  return body;
};

function FileDrop({ label, hint, file, onChange, disabled }) {
  return (
    <label className={`dropzone ${file ? "has-file" : ""} ${disabled ? "disabled" : ""}`}>
      <input
        type="file"
        accept="application/pdf,.pdf"
        onChange={(event) => onChange(event.target.files?.[0] ?? null)}
        disabled={disabled}
      />
      <span className="upload-icon">↑</span>
      <span className="drop-label">{file ? file.name : label}</span>
      <span className="drop-hint">{file ? `${(file.size / 1024 / 1024).toFixed(2)} MB` : hint}</span>
    </label>
  );
}

function App() {
  const [clientId, setClientId] = useState("");
  const [clientPassword, setClientPassword] = useState("");
  const [loggedIn, setLoggedIn] = useState(false);
  const [showCreateClient, setShowCreateClient] = useState(false);
  const [newClientId, setNewClientId] = useState("");
  const [newClientTenant, setNewClientTenant] = useState("");
  const [newClientPassword, setNewClientPassword] = useState("");
  const [newClientName, setNewClientName] = useState("");
  const [creatingClient, setCreatingClient] = useState(false);
  const [authNotice, setAuthNotice] = useState(null);
  const [policyFile, setPolicyFile] = useState(null);
  const [documentFile, setDocumentFile] = useState(null);
  const [policyJson, setPolicyJson] = useState("[]");
  const [failedPolicies, setFailedPolicies] = useState([]);
  const [policyLoading, setPolicyLoading] = useState(false);
  const [storeLoading, setStoreLoading] = useState(false);
  const [checkLoading, setCheckLoading] = useState(false);
  const [notice, setNotice] = useState(null);

  const credentialsReady = useMemo(
    () => clientId.trim() && clientPassword.trim(),
    [clientId, clientPassword]
  );

  const logout = () => {
    setLoggedIn(false);
    setClientId("");
    setClientPassword("");
    setPolicyFile(null);
    setDocumentFile(null);
    setPolicyJson("[]");
    setFailedPolicies([]);
    setNotice(null);
    setAuthNotice(null);
    setShowCreateClient(false);
  };

  const requireLogin = () => {
    if (!loggedIn) {
      setNotice({ type: "error", text: "Log in before using the policy tools." });
      return false;
    }
    return true;
  };

  const createClient = async (event) => {
    event.preventDefault();
    setCreatingClient(true);
    setAuthNotice(null);
    try {
      const created = await api("/clients", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          clientId: Number(newClientId),
          clientTenant: newClientTenant,
          clientPassword: newClientPassword,
          clientName: newClientName
        })
      });
      setClientId(String(created.clientId));
      setClientPassword(newClientPassword);
      setShowCreateClient(false);
      setAuthNotice({ type: "success", text: "Client created. You can now continue." });
      setNewClientId("");
      setNewClientTenant("");
      setNewClientPassword("");
      setNewClientName("");
    } catch (error) {
      setAuthNotice({ type: "error", text: error.message });
    } finally {
      setCreatingClient(false);
    }
  };

  const extractPolicies = async () => {
    if (!requireLogin() || !policyFile) return;
    setPolicyLoading(true);
    setNotice(null);
    try {
      const form = new FormData();
      form.append("file", policyFile);
      const policies = await api("/policy-validator", { method: "POST", body: form });
      setPolicyJson(JSON.stringify(policies, null, 2));
      setNotice({ type: "success", text: `${policies.length} policies extracted. Review and edit them before storing.` });
    } catch (error) {
      setNotice({ type: "error", text: error.message });
    } finally {
      setPolicyLoading(false);
    }
  };

  const storePolicies = async () => {
    if (!requireLogin()) return;
    let policies;
    try {
      policies = JSON.parse(policyJson);
    } catch {
      setNotice({ type: "error", text: "The policy editor contains invalid JSON." });
      return;
    }

    if (!Array.isArray(policies) || policies.some((policy) => typeof policy !== "string")) {
      setNotice({ type: "error", text: "Policies must be a JSON array of strings." });
      return;
    }

    setStoreLoading(true);
    setNotice(null);
    try {
      const stored = await api("/store-policy", {
        method: "POST",
        headers: { "Content-Type": "application/json" },
        body: JSON.stringify({
          clientId: Number(clientId),
          clientPassword,
          policies
        })
      });
      setPolicyJson(JSON.stringify(stored, null, 2));
      setNotice({ type: "success", text: `${stored.length} policies stored with embeddings.` });
    } catch (error) {
      setNotice({ type: "error", text: error.message });
    } finally {
      setStoreLoading(false);
    }
  };

  const checkDocument = async () => {
    if (!requireLogin() || !documentFile) return;
    setCheckLoading(true);
    setNotice(null);
    setFailedPolicies([]);
    try {
      const form = new FormData();
      form.append("clientId", clientId);
      form.append("clientPassword", clientPassword);
      form.append("file", documentFile);
      const failures = await api("/policy-validator/check", { method: "POST", body: form });
      setFailedPolicies(failures);
      setNotice({
        type: failures.length ? "warning" : "success",
        text: failures.length ? `${failures.length} policy failures found.` : "No policy failures found."
      });
    } catch (error) {
      setNotice({ type: "error", text: error.message });
    } finally {
      setCheckLoading(false);
    }
  };

  if (!loggedIn) {
    return (
      <main className="auth-shell">
        <section className="auth-card">
          <div className="brand-mark">PG</div>
          <p className="eyebrow">Document validation</p>
          <h1>Policy Guard</h1>
          <p className="auth-copy">Sign in with your client credentials to manage policies and validate documents.</p>
          {authNotice && <div className={`notice ${authNotice.type}`}>{authNotice.text}</div>}
          {!showCreateClient ? <>
            <div className="field-group">
              <label htmlFor="client-id">Client ID</label>
              <input id="client-id" inputMode="numeric" value={clientId} onChange={(event) => setClientId(event.target.value)} placeholder="1001" />
            </div>
            <div className="field-group">
              <label htmlFor="client-password">Client password</label>
              <input id="client-password" type="password" value={clientPassword} onChange={(event) => setClientPassword(event.target.value)} placeholder="Enter password" />
            </div>
            <button className="primary-button full-width" disabled={!credentialsReady} onClick={() => setLoggedIn(true)}>Continue</button>
            <button className="secondary-button full-width auth-secondary" onClick={() => { setShowCreateClient(true); setAuthNotice(null); }}>Create new client</button>
          </> : <form onSubmit={createClient}>
            <div className="field-group"><label htmlFor="new-client-id">Client ID</label><input id="new-client-id" inputMode="numeric" required value={newClientId} onChange={(event) => setNewClientId(event.target.value)} placeholder="1002" /></div>
            <div className="field-group"><label htmlFor="new-client-name">Client name</label><input id="new-client-name" required value={newClientName} onChange={(event) => setNewClientName(event.target.value)} placeholder="Acme Client" /></div>
            <div className="field-group"><label htmlFor="new-client-tenant">Tenant</label><input id="new-client-tenant" required value={newClientTenant} onChange={(event) => setNewClientTenant(event.target.value)} placeholder="acme-tenant" /></div>
            <div className="field-group"><label htmlFor="new-client-password">Password</label><input id="new-client-password" type="password" required value={newClientPassword} onChange={(event) => setNewClientPassword(event.target.value)} placeholder="Choose a password" /></div>
            <button className="primary-button full-width" disabled={creatingClient}>{creatingClient ? "Creating…" : "Create client"}</button>
            <button type="button" className="secondary-button full-width auth-secondary" onClick={() => setShowCreateClient(false)}>Back to login</button>
          </form>}
          <p className="auth-footnote">Testing account: 1001 / REPLACE_WITH_TEST_CLIENT_PASSWORD</p>
        </section>
      </main>
    );
  }

  return (
    <main className="app-shell">
      <header className="topbar">
        <div className="brand-lockup">
          <div className="brand-mark small">PG</div>
          <div><p className="eyebrow">Document validation</p><strong>Policy Guard</strong></div>
        </div>
        <div className="session-pill"><span className="status-dot" /> Client {clientId}<button onClick={logout}>Log out</button></div>
      </header>

      <section className="hero">
        <div><p className="eyebrow">Compliance workspace</p><h1>Turn documents into decisions.</h1><p>Extract policy language, refine it with a human review, then test any document against the stored policy set.</p></div>
        <div className="hero-stat"><span>ACTIVE CLIENT</span><strong>{clientId}</strong><small>Protected workspace</small></div>
      </section>

      {notice && <div className={`notice ${notice.type}`}>{notice.text}</div>}

      <section className="workspace-grid">
        <article className="panel">
          <div className="panel-heading"><div><span className="step">01</span><h2>Build policy set</h2></div><span className="panel-tag">Extract & store</span></div>
          <p className="panel-description">Upload a policy PDF, review the extracted JSON, make any corrections, and store the final policies with embeddings.</p>
          <FileDrop label="Upload policy PDF" hint="PDF up to 50 MB" file={policyFile} onChange={setPolicyFile} disabled={policyLoading || storeLoading} />
          <div className="button-row"><button className="secondary-button" disabled={!policyFile || policyLoading} onClick={extractPolicies}>{policyLoading ? "Extracting…" : "Extract policies"}</button></div>
          <div className="editor-heading"><span>Editable policy JSON</span><span className="format-hint">string[]</span></div>
          <textarea className="json-editor" value={policyJson} onChange={(event) => setPolicyJson(event.target.value)} spellCheck="false" aria-label="Editable policy JSON" />
          <button className="primary-button full-width" disabled={storeLoading || policyJson.trim() === "[]"} onClick={storePolicies}>{storeLoading ? "Generating embeddings…" : "Store policies"}</button>
        </article>

        <article className="panel validation-panel">
          <div className="panel-heading"><div><span className="step orange">02</span><h2>Validate document</h2></div><span className="panel-tag orange-tag">RAG check</span></div>
          <p className="panel-description">Upload an operational document and find the policies it fails using semantic retrieval and model evaluation.</p>
          <FileDrop label="Upload document PDF" hint="PDF up to 50 MB" file={documentFile} onChange={setDocumentFile} disabled={checkLoading} />
          <button className="primary-button full-width" disabled={!documentFile || checkLoading} onClick={checkDocument}>{checkLoading ? "Checking policies…" : "Check document"}</button>
          <div className="results-heading"><span>Failed policies</span>{failedPolicies.length > 0 && <span className="failure-count">{failedPolicies.length} found</span>}</div>
          <div className="results-box">
            {failedPolicies.length === 0 ? <div className="empty-results"><span className="empty-icon">✓</span><strong>No failures yet</strong><span>Results from your next document check will appear here.</span></div> : failedPolicies.map((failure, index) => <div className="failure-item" key={`${failure.policy}-${index}`}><div className="failure-number">{String(index + 1).padStart(2, "0")}</div><div><strong>{failure.policy}</strong><p>{failure.reason}</p></div></div>)}
          </div>
        </article>
      </section>
      <footer>PDF content is sent to the configured Azure AI deployment for analysis.</footer>
    </main>
  );
}

createRoot(document.getElementById("root")).render(<App />);
