import i18n from 'i18next'
import { initReactI18next } from 'react-i18next'

// pt-PT primary, en fallback (§6 / NFR-3). All visible strings go through t().
const resources = {
  'pt-PT': {
    translation: {
      app: {
        title: 'Estaleiro',
      },
      nav: {
        dashboard: 'Painel',
        plan: 'Plano de trabalhos',
      },
      common: {
        loading: 'A carregar…',
        error: 'Ocorreu um erro',
      },
      lang: {
        switch: 'Mudar idioma',
      },
      auth: {
        title: 'Iniciar sessão',
        email: 'Email',
        password: 'Palavra-passe',
        signIn: 'Entrar',
        signUp: 'Criar conta',
        signOut: 'Sair',
        busy: 'A processar…',
        notConfigured:
          'Supabase não configurado — defina VITE_SUPABASE_URL e VITE_SUPABASE_ANON_KEY.',
        signUpPending: 'Conta criada. Verifique o seu email para confirmar o registo.',
        errorPrefix: 'Erro: {{message}}',
      },
      dashboard: {
        title: 'Painel',
        placeholder: 'Concursos, prazos legais e estado das obras aparecerão aqui (Fase 1).',
        signedInAs: 'Sessão iniciada como {{email}}',
        apiHealth: 'Estado da API',
        apiUrl: 'Endereço da API',
        checking: 'A verificar…',
        healthy: 'Operacional ({{status}})',
        unreachable: 'API indisponível',
        openPlan: 'Abrir o plano de trabalhos (protótipo Gantt)',
      },
      plan: {
        title: 'Plano de trabalhos — 90 dias (fixture)',
        day0: 'Início do plano',
        loadError: 'Não foi possível carregar o plano',
        expandAll: 'Expandir tudo',
        collapseAll: 'Recolher tudo',
        taskCount: '{{visible}} de {{total}} tarefas',
        columns: {
          id: 'ID',
          name: 'Nome',
          duration: 'Duração',
          start: 'Início',
          finish: 'Fim',
          predecessors: 'Predecessoras',
        },
        legend: {
          task: 'Tarefa',
          summary: 'Resumo',
          critical: 'Crítica',
          milestone: 'Marco',
        },
        tree: {
          expand: 'Expandir',
          collapse: 'Recolher',
        },
      },
    },
  },
  en: {
    translation: {
      app: {
        title: 'Estaleiro',
      },
      nav: {
        dashboard: 'Dashboard',
        plan: 'Work plan',
      },
      common: {
        loading: 'Loading…',
        error: 'An error occurred',
      },
      lang: {
        switch: 'Switch language',
      },
      auth: {
        title: 'Sign in',
        email: 'Email',
        password: 'Password',
        signIn: 'Sign in',
        signUp: 'Sign up',
        signOut: 'Sign out',
        busy: 'Working…',
        notConfigured:
          'Supabase not configured — set VITE_SUPABASE_URL and VITE_SUPABASE_ANON_KEY.',
        signUpPending: 'Account created. Check your email to confirm the registration.',
        errorPrefix: 'Error: {{message}}',
      },
      dashboard: {
        title: 'Dashboard',
        placeholder:
          'Tenders, statutory deadlines and works status will appear here (Phase 1).',
        signedInAs: 'Signed in as {{email}}',
        apiHealth: 'API health',
        apiUrl: 'API address',
        checking: 'Checking…',
        healthy: 'Healthy ({{status}})',
        unreachable: 'API unreachable',
        openPlan: 'Open the work plan (Gantt spike)',
      },
      plan: {
        title: 'Work plan — 90 days (fixture)',
        day0: 'Plan start',
        loadError: 'Could not load the plan',
        expandAll: 'Expand all',
        collapseAll: 'Collapse all',
        taskCount: '{{visible}} of {{total}} tasks',
        columns: {
          id: 'ID',
          name: 'Name',
          duration: 'Duration',
          start: 'Start',
          finish: 'Finish',
          predecessors: 'Predecessors',
        },
        legend: {
          task: 'Task',
          summary: 'Summary',
          critical: 'Critical',
          milestone: 'Milestone',
        },
        tree: {
          expand: 'Expand',
          collapse: 'Collapse',
        },
      },
    },
  },
} as const

void i18n.use(initReactI18next).init({
  resources,
  lng: 'pt-PT',
  fallbackLng: 'en',
  interpolation: { escapeValue: false },
  react: { useSuspense: false },
})

export default i18n
