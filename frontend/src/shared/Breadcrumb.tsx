import { Link } from "react-router-dom";

type Crumb = { label: string; to?: string };

export function Breadcrumb({ items }: Readonly<{ items: Crumb[] }>) {
  return (
    <nav className="breadcrumb" aria-label="Ruta de navegación">
      <ol>
        {items.map((item, index) => (
          <li key={item.label} aria-current={index === items.length - 1 ? "page" : undefined}>
            {item.to ? <Link to={item.to}>{item.label}</Link> : item.label}
          </li>
        ))}
      </ol>
    </nav>
  );
}
