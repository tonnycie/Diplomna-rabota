import { kratkaData, minuti } from '../../api/blog';
import type { KartaNaStatiya as Karta } from '../../api/blog';

interface KartaNaStatiyaProps {
  karta: Karta;
  /** „Свързани статии“ са по-тихи: без бутона, рубриката е над заглавието. */
  vid?: 'spisak' | 'svarzana';
}

/**
 * Картата на статия (5.3). **Една** връзка — на заглавието, а невидимият ѝ слой
 * покрива цялата карта; „Прочети повече“ е само вид. Без картинка полето е празно,
 * със същата височина.
 */
export function KartaNaStatiya({ karta, vid = 'spisak' }: KartaNaStatiyaProps) {
  return (
    <article className={`blog-karta blog-karta--${vid}`}>
      <div className="blog-karta__snimka">
        {karta.image && (
          <img src={`/media/${karta.image.id}/card`} alt={karta.image.alt ?? ''} loading="lazy" width={400} height={225} />
        )}
      </div>

      {vid === 'spisak' && karta.category && <span className="blog-karta__rubrika">{karta.category.name}</span>}

      <div className="blog-karta__tyalo">
        {vid === 'svarzana' && karta.category && (
          <span className="blog-karta__rubrika-tiho">{karta.category.name}</span>
        )}

        {vid === 'spisak' && (
          <p className="blog-karta__meta">
            <time dateTime={karta.publishedAt}>{kratkaData(karta.publishedAt)}</time>
            <span aria-hidden="true">·</span>
            <span>{minuti(karta.readingMinutes)}</span>
          </p>
        )}

        <h3 className="blog-karta__zaglavie">
          <a href={karta.url}>{karta.title}</a>
        </h3>

        {karta.excerpt && <p className="blog-karta__otkas">{karta.excerpt}</p>}

        {vid === 'spisak' ? (
          <span className="blog-karta__poveche" aria-hidden="true">
            Прочети повече
            <svg width="13" height="13" viewBox="0 0 24 24" fill="none" stroke="currentColor" strokeWidth="2.2" strokeLinecap="round" strokeLinejoin="round">
              <path d="M5 12h13M12 5l7 7-7 7" />
            </svg>
          </span>
        ) : (
          <p className="blog-karta__meta blog-karta__meta--dolu">
            <time dateTime={karta.publishedAt}>{kratkaData(karta.publishedAt)}</time> · {karta.readingMinutes} мин.
          </p>
        )}
      </div>
    </article>
  );
}
