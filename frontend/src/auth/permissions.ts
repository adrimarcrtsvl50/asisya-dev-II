// Mismas políticas que aplica la API. Aquí solo sirven para no mostrar lo que el rol no puede usar:
// la autorización real la decide siempre el servidor.

export type Permission = "catalog.write" | "catalog.bulk";

const grants: Record<Permission, readonly string[]> = {
  "catalog.write": ["Admin", "Editor"],
  "catalog.bulk": ["Admin", "Service"]
};

export function can(role: string | undefined, permission: Permission): boolean {
  return role !== undefined && grants[permission].includes(role);
}
