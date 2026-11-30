import type { ReactNode } from 'react';
import { Link } from 'react-router';

import './DetailPage.css';

export type StatusTon = 'uspeh' | 'chakane' | 'greshka' | 'neutralen';

export interface DetailSection {
  id: string;
  title: string;
  content: ReactNode;
}

export interface DetailAction {
  label: string;
  onClick: () => void;
  variant?: 'glaven' | 'opasen';
}

export interface DetailHistoryItem {
  id: string;
  when: string;
  who: string;
  what: string;
}

interface DetailPageProps {
  backTo: string;
  backLabel: string;
  title: string;
  status: { label: string; tone: StatusTon };
  /** Кратки факти под заглавието — код, категория, дата. */
  meta?: ReactNode;
  sections: DetailSection[];
  actions?: DetailAction[];
  history?: DetailHistoryItem[];
  note?: string;
}

export function DetailPage({
  backTo,
  backLabel,
  title,
  status,
  meta,
  sections,
  actions,
  history,
  note,
}: DetailPageProps) {
  return (
    <article className="detayl">
      <Link to={backTo} className="detayl__nazad">
        ← {backLabel}
      </Link>

      <header className="detayl__glava">
        <h1 className="detayl__zaglavie">{title}</h1>
        <span className={`detayl__status detayl__status--${status.tone}`}>{status.label}</span>
      </header>

      {meta && <p className="detayl__meta">{meta}</p>}

      <div className="detayl__reshetka">
        <div className="detayl__osnovno">
          {sections.map((section) => (
            <section key={section.id} className="detayl__sekciya">
              <h2 className="detayl__podzaglavie">{section.title}</h2>
              {section.content}
            </section>
          ))}
        </div>

        <aside className="detayl__strana">
          {actions && actions.length > 0 && (
            <div className="detayl__karta">
              <h2 className="detayl__podzaglavie">Действия</h2>

              {note && (
                <p className="detayl__belezhka" role="status">
                  {note}
                </p>
              )}

              <div className="detayl__deystviya">
                {actions.map((action) => (
                  <button
                    key={action.label}
                    type="button"
                    className={
                      action.variant
                        ? `detayl__but detayl__but--${action.variant}`
                        : 'detayl__but'
                    }
                    onClick={action.onClick}
                  >
                    {action.label}
                  </button>
                ))}
              </div>
            </div>
          )}

          {history && history.length > 0 && (
            <div className="detayl__karta">
              <h2 className="detayl__podzaglavie">История</h2>

              <ol className="detayl__istoriya">
                {history.map((item) => (
                  <li key={item.id} className="detayl__sabitie">
                    <span className="detayl__kakvo">{item.what}</span>
                    <span className="detayl__koga">
                      {item.when} · {item.who}
                    </span>
                  </li>
                ))}
              </ol>
            </div>
          )}
        </aside>
      </div>
    </article>
  );
}

/** Ред „етикет — стойност“ вътре в секция. */
export function DetailRed({ label, children }: { label: string; children: ReactNode }) {
  return (
    <div className="detayl__red">
      <dt>{label}</dt>
      <dd>{children}</dd>
    </div>
  );
}