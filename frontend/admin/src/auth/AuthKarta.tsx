import type { ReactNode } from 'react';

import './AuthKarta.css';

interface AuthKartaProps {
  /** Какво се иска от човека на този екран. */
  lead: string;
  error?: string | null;
  success?: string | null;
  children?: ReactNode;
  /** Връзките под картата — „Забравена парола“, „Към входа“. */
  footer?: ReactNode;
  onSubmit: (event: React.FormEvent<HTMLFormElement>) => void;
}

/**
 * Картата, върху която стоят всички екрани на удостоверяването: вход,
 * забравена парола, нова парола, приемане на покана. Четирите екрана имат
 * един и същ вид и един и същ скелет, затова скелетът живее на едно място —
 * иначе дребна разлика в padding-а между „вход“ и „нова парола“ изглежда
 * като чужда страница точно в мига, когато човекът е най-подозрителен.
 */
export function AuthKarta({
  lead,
  error,
  success,
  children,
  footer,
  onSubmit,
}: AuthKartaProps) {
  return (
    <main className="vhod">
      <form className="vhod__karta" onSubmit={onSubmit}>
        <h1 className="vhod__logo">Перо.</h1>
        <p className="vhod__lead">{lead}</p>

        {/* role="alert" прекъсва екранния четец веднага; role="status" го
            казва, когато човекът спре да пише. Грешката е спешна, успехът
            не е. */}
        {error && (
          <p className="vhod__greshka" role="alert">
            {error}
          </p>
        )}

        {success && (
          <p className="vhod__uspeh" role="status">
            {success}
          </p>
        )}

        {children}

        {footer && <div className="vhod__podnozhie">{footer}</div>}
      </form>
    </main>
  );
}

interface VhodnoPoleProps {
  id: string;
  label: string;
  type?: string;
  autoComplete?: string;
  value: string;
  onChange: (value: string) => void;
  required?: boolean;
  hint?: string;
}

/**
 * Поле в картата. Различава се от `Pole` в панела: там етикетът и полето са
 * разделени заради таблиците и дългите форми, тук всичко е в един `label`,
 * защото картата е тясна и редът е един.
 */
export function VhodnoPole({
  id,
  label,
  type = 'text',
  autoComplete,
  value,
  onChange,
  required = true,
  hint,
}: VhodnoPoleProps) {
  const hintId = hint ? `${id}-podskazka` : undefined;

  return (
    <label className="vhod__pole" htmlFor={id}>
      {label}
      <input
        id={id}
        name={id}
        type={type}
        autoComplete={autoComplete}
        required={required}
        value={value}
        aria-describedby={hintId}
        onChange={(event) => onChange(event.target.value)}
      />
      {hint && (
        <span className="vhod__podskazka" id={hintId}>
          {hint}
        </span>
      )}
    </label>
  );
}
