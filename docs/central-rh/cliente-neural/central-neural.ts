/**
 * Cliente da Central Neural para a Central de RH (tarefa P5).
 *
 * É a ÚNICA porta da Central de RH para a Central Neural: o código do RH não chama a neural de outro jeito.
 * Mão única: a Central de RH pergunta e a neural responde; a neural nunca chama a Central de RH.
 *
 * Requisitos: Node 18 ou mais novo (usa o fetch nativo). Sem dependências. Copie este arquivo para o projeto
 * da Central de RH (ex.: src/neural/central-neural.ts) e crie o cliente com as variáveis do .env:
 *
 *   const neural = new CentralNeuralClient({
 *     baseUrl: process.env.CENTRAL_NEURAL_URL!,      // ex.: http://192.168.0.128:5080
 *     apiKey: process.env.CENTRAL_NEURAL_API_KEY!,   // rhk_… (nunca no Git nem no Trello)
 *   });
 *
 * O cofre da Central Neural exige um token de uso único por requisição: o cliente pede o token (rht_…) com a
 * chave fixa (rhk_…) antes de cada chamada, sozinho. O IP de quem chama precisa estar liberado no cofre.
 *
 * Contrato: docs/central-rh/contratos.md (seções 2 a 6). Respostas trazem `contract: "rh-analise/1"`.
 * Para testar sem a neural, implemente a interface `CentralNeural` com dados fictícios.
 */

// ---------------------------------------------------------------- tipos

export type Difficulty = 1 | 2 | 3;

export interface Anchors { "1": string; "2": string; "3": string; "4": string; "5": string }

export interface Evidence { case: string; excerpt: string; outcome: "won" | "lost" }

export interface CompetenceStats {
  wonSeen: number; wonRead: number; lostSeen: number; lostRead: number;
  wonRate: number; lostRate: number; difference: number;
}

/** Uma competência da persona. `weight` vai de 0 a 100; a soma da versão é 100. `code` é estável entre versões. */
export interface Competence {
  code: string; name: string; description: string; weight: number;
  anchors: Anchors; evidence: Evidence[]; stats: CompetenceStats | null;
}

export interface Finding { code: string; name: string; description: string; reason: string; stats: CompetenceStats | null; evidence: Evidence[] }

export interface PersonaDiff {
  from: number | null; entered: string[]; left: string[];
  weights: { code: string; from: number; to: number }[]; anchorsChanged: string[];
}

export type VersionStatus = "building" | "ready" | "failed";

export interface PersonaVersionHead {
  number: number; status: VersionStatus; origin: "build" | "recalibration"; previous: number | null;
  createdAt: string; createdBy: string; finishedAt: string | null; from: string; to: string;
  manualVersion: number | null; active: boolean; activatedAt: string | null; activatedBy: string;
  competences: number; error: string;
}

/** Uma versão completa: o que a Central de RH copia para rh.persona_versoes e rh.persona_competencias. */
export interface PersonaVersion extends Omit<PersonaVersionHead, "competences"> {
  contract: string;
  competences: Competence[]; divergences: Finding[]; newCandidates: Finding[];
  diff: PersonaDiff; basis: Record<string, unknown>; report: Record<string, unknown>;
}

export interface PersonaRules { competenceRate?: number; newRate?: number; minPerGroup?: number; perGroup?: number }

export interface JobState { running: boolean; startedAt: string | null; finishedAt: string | null; progress: string; error: string; startedBy: string }

export interface Jobs { build: JobState; seed: JobState; personasMissing: { easy: number; medium: number; hard: number } }

export interface CompareRow {
  code: string; change: "entered" | "left" | "changed" | "same";
  from: { name: string; description: string; weight: number; anchors: Anchors } | null;
  to: { name: string; description: string; weight: number; anchors: Anchors } | null;
}

/** A nota de uma fase. Vai inteira para rh.avaliacoes: score → nota, detail → detalhe, evaluator → avaliador. */
export interface Evaluation {
  contract: string; phase: 1 | 2 | 3; score: number; personaVersion: number; evaluator: string;
  difficulty: Difficulty | null;
  detail: { competence: string; name: string; weight: number; score: number; justification: string; excerpts: string[] }[];
  notMeasured: string[]; ignored: string[]; productErrors: string[];
}

export interface InterviewAnswer { competence: string; score: 1 | 2 | 3 | 4 | 5; evidence: string }

/** Com `questionId` (questão já enviada em /rh/questions) ou com a questão inteira. */
export type TestAnswer =
  | { questionId: string; response: string }
  | {
      competence: string; type: "multipla_escolha" | "escrita"; statement: string;
      alternatives?: { id: string; text: string }[]; answer?: string; weight?: number; response: string;
    };

export interface TranscriptTurn { author: "cliente" | "candidata"; text: string; em?: string }

export interface DecisionForRecalibration {
  personaVersion: number; finalScore?: number; decision: "contratar" | "nao_contratar"; againstSuggestion: boolean;
  /** Só da lista. Texto livre é recusado (400). */
  reasonCode?: "peso_alto" | "peso_baixo" | "ancora_errada" | "fora_da_competencia";
  reasonCompetence?: string;
  /** Nota 0 a 100 de cada competência, como saiu nas avaliações. */
  competences: Record<string, number>;
}

export interface Recalibration {
  contract: string; created: boolean; version: PersonaVersion | null;
  report: {
    baseVersion: number; decisions: number; against: number; used: number; otherVersions: number; agreementRate: number;
    adjustments: { code: string; from: number; to: number; signal: number; consistency: number; decisions: number }[];
    anchorsToReview: string[]; notes: string[];
  };
}

export interface ClientPersona {
  id: string; code: string; scenario: string; profile: Record<string, unknown>; temperament: string; typicalObjection: string;
  text: string; difficulty: Difficulty | null; status: "proposed" | "approved" | "rejected"; decidedBy: string;
  decidedAt: string | null; reason: string; synthetic: true; createdAt: string; updatedAt: string; updatedBy: string;
}

export interface GeneratedPersona {
  ageRange: string; benefitType: string; marginSituation: string; product: string;
  temperament: string; typicalObjection: string; difficulty: Difficulty;
}

export interface Question {
  id: string; competence: string; type: "multiple_choice" | "written"; statement: string;
  alternatives: { id: string; text: string }[]; answer: string; weight: number; active: boolean; inactiveReason: string;
}

export interface KnowledgeCheck { verdict: "correct" | "partial" | "incorrect" | "no_basis"; errors: string[]; missing: string[]; explanation: string; sources: string[] }

export interface ClientReaction { reply: string; state: "interested" | "doubtful" | "resistant" | "irritated" | "convinced" | "gave_up"; ended: boolean }

// ---------------------------------------------------------------- a interface (para trocar por um dublê nos testes)

export interface CentralNeural {
  status(): Promise<{ attendants: number; strengths: number; knowledge: number; cases: number }>;

  // P6/P7: persona por competências
  buildPersona(options?: { from?: string; to?: string; rules?: PersonaRules }): Promise<{ number: number; status: VersionStatus }>;
  jobs(): Promise<Jobs>;
  currentPersona(): Promise<PersonaVersion | null>;
  personaVersions(): Promise<PersonaVersionHead[]>;
  personaVersion(number: number): Promise<PersonaVersion>;
  comparePersona(from: number, to: number): Promise<{ diff: PersonaDiff; rows: CompareRow[] }>;
  activatePersona(number: number, by: string): Promise<PersonaVersion>;
  /** Espera o recálculo terminar (consulta a cada `everyMs`). Devolve a versão pronta ou lança o erro dela. */
  waitPersona(number: number, everyMs?: number, maxMs?: number): Promise<PersonaVersion>;

  // P8/P9/P10: avaliadores (sem memória: a Central de RH grava a nota em rh.avaliacoes)
  evaluateInterview(answers: InterviewAnswer[], personaVersion?: number): Promise<Evaluation>;
  evaluateTest(answers: TestAnswer[], personaVersion?: number): Promise<Evaluation>;
  evaluateSimulation(input: {
    transcript: TranscriptTurn[]; difficulty?: Difficulty; personaVersion?: number;
    clientPersonaId?: string; clientPersona?: Record<string, unknown>;
  }): Promise<Evaluation>;

  // P11: personas de cliente
  seedPersonas(distribution?: { easy?: number; medium?: number; hard?: number }): Promise<{ toGenerate: { easy: number; medium: number; hard: number } }>;
  generatePersonas(count: number, difficulty?: Difficulty, avoid?: string[]): Promise<GeneratedPersona[]>;
  personas(status?: "proposed" | "approved" | "rejected"): Promise<ClientPersona[]>;
  savePersona(id: string, persona: Partial<Omit<ClientPersona, "id">> & { code: string }): Promise<ClientPersona>;
  decidePersona(id: string, status: "approved" | "rejected" | "proposed", decidedBy: string, reason?: string): Promise<ClientPersona>;

  // P12: recalibração (só depois do piloto)
  recalibrate(decisions: DecisionForRecalibration[], baseVersion?: number): Promise<Recalibration>;

  // O que já existia (N6 e banco de questões)
  checkKnowledge(question: string, answer: string): Promise<KnowledgeCheck>;
  clientReaction(persona: Record<string, unknown>, conversation: { role: "client" | "attendant"; text: string }[]): Promise<ClientReaction>;
  questions(): Promise<Question[]>;
  saveQuestion(id: string, question: Omit<Question, "id" | "inactiveReason"> & { inactiveReason?: string }): Promise<Question>;
  verifyLogin(email: string, password: string): Promise<{ name: string; email: string } | null>;
}

// ---------------------------------------------------------------- erros

/** Erro da Central Neural. `retryable`: 502/504/429 (IA falhou, demorou ou passou do teto por minuto); pode tentar de novo. */
export class CentralNeuralError extends Error {
  constructor(readonly status: number, message: string, readonly path: string) {
    super(`Central Neural ${status} em ${path}: ${message}`);
    this.name = "CentralNeuralError";
  }

  get retryable(): boolean {
    return this.status === 429 || this.status === 502 || this.status === 503 || this.status === 504;
  }
}

// ---------------------------------------------------------------- o cliente

export interface CentralNeuralOptions {
  baseUrl: string;
  apiKey: string;
  /** Prazo de cada chamada. A neural espera a IA por 90 s; o padrão aqui é 120 s. */
  timeoutMs?: number;
  /** Para testes: outro fetch. */
  fetch?: typeof fetch;
}

export class CentralNeuralClient implements CentralNeural {
  private readonly base: string;
  private readonly key: string;
  private readonly timeoutMs: number;
  private readonly http: typeof fetch;

  constructor(options: CentralNeuralOptions) {
    if (!options.apiKey?.startsWith("rhk_")) throw new Error("CENTRAL_NEURAL_API_KEY precisa ser a chave rhk_… da Central Neural.");
    this.base = options.baseUrl.replace(/\/+$/, "") + "/api/v1";
    this.key = options.apiKey;
    this.timeoutMs = options.timeoutMs ?? 120_000;
    this.http = options.fetch ?? fetch;
  }

  /** Um token de uso único (vale 2 minutos e uma requisição). */
  private async token(): Promise<string> {
    const res = await this.http(`${this.base}/rh/token`, {
      method: "POST",
      headers: { Authorization: `Bearer ${this.key}` },
      signal: AbortSignal.timeout(15_000),
    });
    const body = await this.read(res, "/rh/token");
    return (body as { token: string }).token;
  }

  private async read(res: Response, path: string): Promise<unknown> {
    const text = await res.text();
    let body: unknown = null;
    try { body = text ? JSON.parse(text) : null; } catch { body = { error: text }; }
    if (!res.ok) {
      const message = (body as { error?: string } | null)?.error ?? res.statusText;
      throw new CentralNeuralError(res.status, message, path);
    }
    return body;
  }

  private async call<T>(method: string, path: string, body?: unknown): Promise<T> {
    const token = await this.token();
    const res = await this.http(`${this.base}${path}`, {
      method,
      headers: { Authorization: `Bearer ${token}`, ...(body === undefined ? {} : { "Content-Type": "application/json" }) },
      body: body === undefined ? undefined : JSON.stringify(body),
      signal: AbortSignal.timeout(this.timeoutMs),
    });
    return (await this.read(res, path)) as T;
  }

  status() { return this.call<{ attendants: number; strengths: number; knowledge: number; cases: number }>("GET", "/rh"); }

  buildPersona(options: { from?: string; to?: string; rules?: PersonaRules } = {}) {
    return this.call<{ number: number; status: VersionStatus }>("POST", "/rh/persona/build", options);
  }

  jobs() { return this.call<Jobs>("GET", "/rh/persona/jobs"); }

  async currentPersona() {
    try { return await this.call<PersonaVersion>("GET", "/rh/persona"); } catch (e) {
      if (e instanceof CentralNeuralError && e.status === 404) return null;
      throw e;
    }
  }

  async personaVersions() { return (await this.call<{ versions: PersonaVersionHead[] }>("GET", "/rh/persona/versions")).versions; }

  personaVersion(number: number) { return this.call<PersonaVersion>("GET", `/rh/persona/versions/${number}`); }

  comparePersona(from: number, to: number) {
    return this.call<{ diff: PersonaDiff; rows: CompareRow[] }>("GET", `/rh/persona/compare?from=${from}&to=${to}`);
  }

  activatePersona(number: number, by: string) { return this.call<PersonaVersion>("POST", `/rh/persona/versions/${number}/activate`, { by }); }

  async waitPersona(number: number, everyMs = 10_000, maxMs = 30 * 60_000) {
    const until = Date.now() + maxMs;
    for (;;) {
      const v = await this.personaVersion(number);
      if (v.status === "ready") return v;
      if (v.status === "failed") throw new CentralNeuralError(409, v.error || "O recálculo falhou.", `/rh/persona/versions/${number}`);
      if (Date.now() > until) throw new CentralNeuralError(504, "O recálculo ainda não terminou.", `/rh/persona/versions/${number}`);
      await new Promise((r) => setTimeout(r, everyMs));
    }
  }

  evaluateInterview(answers: InterviewAnswer[], personaVersion?: number) {
    return this.call<Evaluation>("POST", "/rh/evaluations/interview", { personaVersion, answers });
  }

  evaluateTest(answers: TestAnswer[], personaVersion?: number) {
    return this.call<Evaluation>("POST", "/rh/evaluations/test", { personaVersion, answers });
  }

  evaluateSimulation(input: {
    transcript: TranscriptTurn[]; difficulty?: Difficulty; personaVersion?: number;
    clientPersonaId?: string; clientPersona?: Record<string, unknown>;
  }) {
    const transcript = input.transcript.map((t) => ({ author: t.author, text: t.text }));
    return this.call<Evaluation>("POST", "/rh/evaluations/simulation", { ...input, transcript });
  }

  seedPersonas(distribution: { easy?: number; medium?: number; hard?: number } = {}) {
    return this.call<{ toGenerate: { easy: number; medium: number; hard: number } }>("POST", "/rh/personas/seed", distribution);
  }

  async generatePersonas(count: number, difficulty?: Difficulty, avoid: string[] = []) {
    return (await this.call<{ personas: GeneratedPersona[] }>("POST", "/rh/personas/generate", { count, difficulty, avoid })).personas;
  }

  async personas(status?: "proposed" | "approved" | "rejected") {
    return (await this.call<{ personas: ClientPersona[] }>("GET", `/rh/personas${status ? `?status=${status}` : ""}`)).personas;
  }

  savePersona(id: string, persona: Partial<Omit<ClientPersona, "id">> & { code: string }) {
    return this.call<ClientPersona>("PUT", `/rh/personas/${id}`, persona);
  }

  decidePersona(id: string, status: "approved" | "rejected" | "proposed", decidedBy: string, reason?: string) {
    return this.call<ClientPersona>("PATCH", `/rh/personas/${id}`, { status, decidedBy, reason });
  }

  recalibrate(decisions: DecisionForRecalibration[], baseVersion?: number) {
    return this.call<Recalibration>("POST", "/rh/persona/recalibrate", { baseVersion, decisions });
  }

  checkKnowledge(question: string, answer: string) { return this.call<KnowledgeCheck>("POST", "/rh/knowledge/check", { question, answer }); }

  clientReaction(persona: Record<string, unknown>, conversation: { role: "client" | "attendant"; text: string }[]) {
    return this.call<ClientReaction>("POST", "/rh/client/reaction", { persona, conversation });
  }

  async questions() { return (await this.call<{ questions: Question[] }>("GET", "/rh/questions")).questions; }

  saveQuestion(id: string, question: Omit<Question, "id" | "inactiveReason"> & { inactiveReason?: string }) {
    return this.call<Question>("PUT", `/rh/questions/${id}`, question);
  }

  async verifyLogin(email: string, password: string) {
    try { return await this.call<{ name: string; email: string }>("POST", "/rh/auth/verify", { email, password }); } catch (e) {
      if (e instanceof CentralNeuralError && (e.status === 401 || e.status === 403)) return null;
      throw e;
    }
  }
}
