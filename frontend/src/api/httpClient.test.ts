import { http, HttpResponse } from "msw";
import { describe, expect, it, vi } from "vitest";
import { can } from "../auth/permissions";
import { onSessionEnded, readSession } from "../services/session";
import { isCancelled, money, problemMessage, statusOf } from "../shared/format";
import { signIn, TEST_TOKEN } from "../test/render";
import { api, server } from "../test/server";
import { httpClient } from "./httpClient";

describe("interceptor de solicitudes", () => {
  it("añade el token como Bearer a cada solicitud", async () => {
    signIn("Admin");
    let authorization: string | null = null;
    server.use(
      http.get(api("/Supplier"), ({ request }) => {
        authorization = request.headers.get("Authorization");
        return HttpResponse.json([]);
      })
    );

    await httpClient.get("/Supplier");

    expect(authorization).toBe(`Bearer ${TEST_TOKEN}`);
  });

  it("no envía la cabecera cuando no hay sesión o el token ya venció", async () => {
    signIn("Admin", "prueba", -1000);
    let authorization: string | null = "sin evaluar";
    server.use(
      http.get(api("/Supplier"), ({ request }) => {
        authorization = request.headers.get("Authorization");
        return HttpResponse.json([]);
      })
    );

    await httpClient.get("/Supplier");

    expect(authorization).toBeNull();
  });
});

describe("interceptor de respuestas", () => {
  it("termina la sesión cuando la API rechaza el token", async () => {
    signIn("Admin");
    const ended = vi.fn();
    const unsubscribe = onSessionEnded(ended);
    server.use(http.get(api("/Products"), () => new HttpResponse(null, { status: 401 })));

    await expect(httpClient.get("/Products")).rejects.toMatchObject({ response: { status: 401 } });

    expect(ended).toHaveBeenCalledTimes(1);
    expect(readSession()).toBeNull();
    unsubscribe();
  });

  it("no termina la sesión por un 401 del propio inicio de sesión ni por otros errores", async () => {
    signIn("Admin");
    server.use(
      http.post(api("/Auth/login"), () => new HttpResponse(null, { status: 401 })),
      http.get(api("/Products"), () => new HttpResponse(null, { status: 403 }))
    );

    await expect(httpClient.post("/Auth/login", {})).rejects.toBeDefined();
    await expect(httpClient.get("/Products")).rejects.toBeDefined();

    expect(readSession()).not.toBeNull();
  });
});

describe("mensajes de error", () => {
  async function failure(response: Response): Promise<unknown> {
    server.use(http.get(api("/Products"), () => response));
    return httpClient.get("/Products").catch((error: unknown) => error);
  }

  it("junta los mensajes de validación por campo", async () => {
    const error = await failure(
      HttpResponse.json(
        {
          status: 400,
          errors: { productName: ["El nombre es obligatorio."], unitPrice: ["El precio no puede ser negativo."] }
        },
        { status: 400 }
      )
    );

    expect(problemMessage(error)).toBe("El nombre es obligatorio. El precio no puede ser negativo.");
    expect(statusOf(error)).toBe(400);
  });

  it("usa el detalle del problema cuando no hay errores por campo", async () => {
    const error = await failure(HttpResponse.json({ detail: "La categoría 'CLOUD' ya existe." }, { status: 409 }));

    expect(problemMessage(error)).toBe("La categoría 'CLOUD' ya existe.");
  });

  it.each([
    [403, "Tu rol no permite esta acción."],
    [412, "Otra persona modificó este registro. Recarga para ver la última versión."],
    [429, "Demasiadas solicitudes. Espera un momento antes de reintentar."]
  ])("explica el estado %i con un mensaje propio", async (status, expected) => {
    const error = await failure(HttpResponse.json({ detail: "texto técnico" }, { status }));

    expect(problemMessage(error)).toBe(expected);
  });

  it("distingue la falta de conexión y los errores que no vienen de la API", async () => {
    const offline = await failure(HttpResponse.error());

    expect(problemMessage(offline)).toBe(
      "No se pudo conectar con el servidor. Revisa tu conexión e inténtalo de nuevo."
    );
    expect(statusOf(offline)).toBeUndefined();
    expect(problemMessage(new Error("otro"))).toBe("No se pudo completar la operación.");
    expect(statusOf(new Error("otro"))).toBeUndefined();
  });

  it("reconoce una solicitud cancelada", async () => {
    const controller = new AbortController();
    controller.abort();

    const error = await httpClient.get("/Products", { signal: controller.signal }).catch((reason: unknown) => reason);

    expect(isCancelled(error)).toBe(true);
    expect(isCancelled(new Error("otro"))).toBe(false);
  });

  it("da formato de moneda colombiana", () => {
    expect(money(3450).replace(/\s/g, " ")).toBe("$ 3.450,00");
    expect(money(19.5).replace(/\s/g, " ")).toBe("$ 19,50");
  });
});

describe("permisos por rol", () => {
  it.each([
    ["Admin", true, true],
    ["Editor", true, false],
    ["Service", false, true],
    ["Reader", false, false],
    [undefined, false, false]
  ])("el rol %s: escribir=%s, cargar=%s", (role, write, bulk) => {
    expect(can(role, "catalog.write")).toBe(write);
    expect(can(role, "catalog.bulk")).toBe(bulk);
  });
});
