
import { api } from "../api.js";
import {
  $,
  $$,
  esc,
  mostrar,
  aviso,
  fecha,
  intentar,
  insignia,
  etiqueta
} from "../ui.js";

const ROLES = [
  "Alumno",
  "Coach",
  "PersonalMedico",
  "Directivo",
  "Administrador"
];

const opcionesRol = (seleccionado) =>
  ROLES.map((r) =>
    `<option value="${r}" ${r === seleccionado ? "selected" : ""}>
      ${esc(etiqueta(r))}
    </option>`
  ).join("");


// ============================================================
// USUARIOS Y ROLES
// ============================================================

async function usuarios(sesion) {
  const lista = await api.get("/api/usuarios");

  mostrar(`
    <h2>Usuarios y roles</h2>

    <form id="form-usuario" class="tarjeta">
      <h3>Dar de alta a un usuario</h3>

      <p class="vacio">
        Los alumnos se registran solos con su correo @ipn.mx.
        Aquí se da de alta al personal (coaches, médicos y directivos).
        Después cada persona crea su contraseña con el código que
        llega a su correo.
      </p>

      <div class="fila-formulario">
        <label>
          Correo institucional
          <input type="email" name="correo" required>
        </label>

        <label>
          Nombre completo
          <input name="nombre" maxlength="120" required>
        </label>

        <label>
          Rol
          <select name="rol">
            ${opcionesRol("Coach")}
          </select>
        </label>
      </div>

      <button type="submit">Dar de alta</button>
    </form>

    <div class="tabla-envoltura">
      <table>
        <thead>
          <tr>
            <th>Correo</th>
            <th>Nombre</th>
            <th>Rol</th>
            <th>Estado</th>
            <th></th>
          </tr>
        </thead>

        <tbody>
          ${lista.map((u) => `
            <tr data-id="${u.id}">
              <td>${esc(u.correo)}</td>
              <td>${esc(u.nombreCompleto)}</td>

              <td>
                <select
                  class="cambiar-rol"
                  ${u.id === sesion.usuarioId ? "disabled" : ""}
                >
                  ${opcionesRol(u.rol)}
                </select>
              </td>

              <td>
                ${
                  u.activo
                    ? insignia("Aprobado").replace("Aprobado", "Activo")
                    : insignia("Rechazado").replace("Rechazado", "Inactivo")
                }
              </td>

              <td>
                ${
                  u.id === sesion.usuarioId
                    ? ""
                    : `
                      <button
                        type="button"
                        class="secundario"
                        data-activo="${u.activo ? "0" : "1"}"
                      >
                        ${u.activo ? "Desactivar" : "Activar"}
                      </button>
                    `
                }
              </td>
            </tr>
          `).join("")}
        </tbody>
      </table>
    </div>
  `);

  $("#form-usuario").addEventListener("submit", async (e) => {
    e.preventDefault();

    const f = e.target.elements;
    let listo = false;

    await intentar(async () => {
      await api.post("/api/usuarios", {
        correo: f.correo.value.trim(),
        nombreCompleto: f.nombre.value.trim(),
        rol: f.rol.value
      });

      listo = true;
    });

    if (listo) {
      aviso("Usuario dado de alta.");
      await usuarios(sesion);
    }
  });

  $("#contenido tbody").addEventListener("change", async (e) => {
    if (!e.target.classList.contains("cambiar-rol")) return;

    const id = Number(e.target.closest("tr").dataset.id);
    let listo = false;

    await intentar(async () => {
      await api.put(`/api/usuarios/${id}/rol`, {
        rol: e.target.value
      });

      listo = true;
    });

    aviso(
      listo ? "Rol actualizado." : "No se pudo cambiar el rol.",
      listo ? "ok" : "error"
    );

    if (!listo) await usuarios(sesion);
  });

  $("#contenido tbody").addEventListener("click", async (e) => {
    const boton = e.target.closest("button[data-activo]");
    if (!boton) return;

    const id = Number(boton.closest("tr").dataset.id);
    let listo = false;

    await intentar(async () => {
      await api.put(`/api/usuarios/${id}/activo`, {
        activo: boton.dataset.activo === "1"
      });

      listo = true;
    });

    if (listo) {
      aviso("Estado del usuario actualizado.");
      await usuarios(sesion);
    }
  });
}


// ============================================================
// BITÁCORA
// ============================================================

async function bitacora() {
  const lista = await api.get("/api/auditoria");

  mostrar(`
    <h2>Bitácora de accesos</h2>

    <p class="vacio">
      Quién consultó o modificó información médica, y cuándo.
    </p>

    ${
      lista.length
        ? `
          <div class="tabla-envoltura">
            <table>
              <thead>
                <tr>
                  <th>Fecha</th>
                  <th>Usuario</th>
                  <th>Acción</th>
                  <th>Recurso</th>
                </tr>
              </thead>

              <tbody>
                ${lista.map((r) => `
                  <tr>
                    <td>${fecha(r.fecha)}</td>
                    <td>${esc(r.usuario)}</td>
                    <td>${esc(r.accion)}</td>
                    <td>${esc(r.recurso)}</td>
                  </tr>
                `).join("")}
              </tbody>
            </table>
          </div>
        `
        : '<p class="vacio">Aún no hay registros.</p>'
    }
  `);
}


// ============================================================
// ACTIVIDADES Y ASIGNACIÓN DE COACHES
// ============================================================

async function actividades() {
  const [lista, usuarios, coaches, deportes] = await Promise.all([
    api.get("/api/actividades"),
    api.get("/api/usuarios"),
    api.get("/api/deportes/coaches"),
    api.get("/api/deportes")
  ]);

  const coachesActivos = usuarios.filter(
    (u) => u.rol === "Coach" && u.activo
  );

  function opcionesCoach(actividad) {
    const autorizados = coaches.filter((c) =>
      c.deportes.some((d) => d.id === actividad.deporteId)
    );

    return `
      <option value="">Sin asignar</option>

      ${autorizados.map((c) => `
        <option
          value="${c.coachId}"
          ${c.coachId === actividad.coachId ? "selected" : ""}
        >
          ${esc(c.coach)}
        </option>
      `).join("")}
    `;
  }

  function opcionesDeporte() {
    return deportes.map((d) => `
      <option value="${d.id}">
        ${esc(d.nombre)}
      </option>
    `).join("");
  }

  mostrar(`
    <h2>Actividades deportivas</h2>

    <section class="tarjeta">
      <h3>Registrar nueva actividad</h3>

      <p class="vacio">
        Puedes utilizar un deporte del catálogo o registrar uno nuevo
        directamente al crear la actividad.
      </p>

      <form id="form-actividad">
        <div class="fila-formulario">
          <label>
            Nombre de la actividad
            <input
              name="nombre"
              maxlength="80"
              minlength="3"
              required
              placeholder="Ej. Entrenamiento de escalada"
            >
          </label>

          <label>
            Deporte
            <select name="modoDeporte" id="modo-deporte">
              <option value="existente">Seleccionar del catálogo</option>
              <option value="nuevo">Registrar deporte nuevo</option>
            </select>
          </label>
        </div>

        <div id="deporte-existente">
          <label>
            Deporte del catálogo
            <select name="deporteId" id="deporte-id">
              ${opcionesDeporte()}
            </select>
          </label>
        </div>

        <div id="deporte-nuevo" hidden>
          <label>
            Nombre del nuevo deporte
            <input
              name="deporteNuevo"
              id="nombre-deporte-nuevo"
              maxlength="100"
              minlength="3"
              placeholder="Ej. Escalada deportiva"
              disabled
            >
          </label>
        </div>

        <div class="fila-formulario">
          <label>
            Horario
            <input
              name="horario"
              maxlength="300"
              required
              placeholder="Ej. Lunes y miércoles 10:00-12:00"
            >
          </label>

          <label>
            Cupo máximo
            <input
              name="cupoMaximo"
              type="number"
              min="1"
              max="500"
              value="20"
              required
            >
          </label>

          <label>
            Coach
            <select name="coachId" id="coach-nuevo">
              <option value="">Sin asignar</option>
              ${coachesActivos.map((c) => `
                <option value="${c.id}">
                  ${esc(c.nombreCompleto)}
                </option>
              `).join("")}
            </select>
          </label>
        </div>

        <p id="ayuda-coach" class="vacio">
          Para un deporte existente, solo podrás asignar coaches
          previamente autorizados.
        </p>

        <button type="submit">
          Registrar actividad
        </button>
      </form>
    </section>

    <h3>Actividades registradas</h3>

    <p class="vacio">
      Aquí puedes asignar a cada actividad un coach autorizado
      para impartir el deporte correspondiente.
      También puedes dejar una actividad sin coach.
    </p>

    <div class="tabla-envoltura">
      <table>
        <thead>
          <tr>
            <th>Actividad</th>
            <th>Deporte</th>
            <th>Instructor del cartel</th>
            <th>Coach asignado</th>
            <th>Cupo</th>
            <th></th>
          </tr>
        </thead>

        <tbody>
          ${lista.map((a) => `
            <tr data-id="${a.id}">
              <td>
                ${esc(a.nombre)}
                <br>
                <small>${esc(a.horario)}</small>
              </td>

              <td>${esc(a.deporte)}</td>

              <td>${esc(a.instructor ?? "—")}</td>

              <td>
                <select class="coach">
                  ${opcionesCoach(a)}
                </select>
              </td>

              <td>
                <input
                  type="number"
                  class="cupo"
                  min="1"
                  max="500"
                  value="${a.cupoMaximo}"
                >
              </td>

              <td>
                <button type="button" data-guardar>
                  Guardar
                </button>
              </td>
            </tr>
          `).join("")}
        </tbody>
      </table>
    </div>
  `);

  // ----------------------------------------------------------
  // FORMULARIO DE ALTA
  // ----------------------------------------------------------

  const formulario = $("#form-actividad");
  const modoDeporte = $("#modo-deporte");
  const contenedorExistente = $("#deporte-existente");
  const contenedorNuevo = $("#deporte-nuevo");
  const inputDeporteNuevo = $("#nombre-deporte-nuevo");
  const selectorDeporte = $("#deporte-id");
  const selectorCoach = $("#coach-nuevo");
  const ayudaCoach = $("#ayuda-coach");

  function actualizarOpcionesCoach() {
    const esNuevo = modoDeporte.value === "nuevo";

    const coachAnterior = selectorCoach.value;

    if (esNuevo) {
      selectorCoach.innerHTML = `
        <option value="">Sin asignar</option>
        ${coachesActivos.map((c) => `
          <option value="${c.id}">
            ${esc(c.nombreCompleto)}
          </option>
        `).join("")}
      `;

      ayudaCoach.textContent =
        "Puedes seleccionar cualquier coach activo. Se generará su autorización para el nuevo deporte al guardar.";
    } else {
      const deporteId = Number(selectorDeporte.value);

      const autorizados = coaches.filter((c) =>
        c.deportes.some((d) => d.id === deporteId)
      );

      selectorCoach.innerHTML = `
        <option value="">Sin asignar</option>
        ${autorizados.map((c) => `
          <option value="${c.coachId}">
            ${esc(c.coach)}
          </option>
        `).join("")}
      `;

      ayudaCoach.textContent =
        "Para un deporte existente, solo podrás asignar coaches previamente autorizados.";
    }

    if (
      [...selectorCoach.options].some(
        (o) => o.value === coachAnterior
      )
    ) {
      selectorCoach.value = coachAnterior;
    }
  }

  function actualizarModoDeporte() {
    const esNuevo = modoDeporte.value === "nuevo";

    contenedorExistente.hidden = esNuevo;
    contenedorNuevo.hidden = !esNuevo;

    selectorDeporte.disabled = esNuevo;
    inputDeporteNuevo.disabled = !esNuevo;

    inputDeporteNuevo.required = esNuevo;
    selectorDeporte.required = !esNuevo;

    actualizarOpcionesCoach();
  }

  modoDeporte.addEventListener("change", actualizarModoDeporte);
  selectorDeporte.addEventListener("change", actualizarOpcionesCoach);

  actualizarModoDeporte();

  formulario.addEventListener("submit", async (e) => {
    e.preventDefault();

    const f = formulario.elements;

    const nombre = f.nombre.value.trim();
    const horario = f.horario.value.trim();
    const cupo = Number(f.cupoMaximo.value);
    const esNuevo = modoDeporte.value === "nuevo";

    if (nombre.length < 3 || nombre.length > 80) {
      aviso("El nombre debe tener entre 3 y 80 caracteres.", "error");
      return;
    }

    if (!horario || horario.length > 300) {
      aviso("Escribe un horario válido.", "error");
      return;
    }

    if (!Number.isInteger(cupo) || cupo < 1 || cupo > 500) {
      aviso("El cupo debe ser un número entero entre 1 y 500.", "error");
      return;
    }

    const solicitud = {
      nombre,
      deporteId: esNuevo ? 0 : Number(f.deporteId.value),
      horario,
      cupoMaximo: cupo,
      tiposDocumentoRequeridos: [],
      coachId: f.coachId.value ? Number(f.coachId.value) : null
    };

    if (esNuevo) {
      const deporteNuevo = f.deporteNuevo.value.trim();

      if (deporteNuevo.length < 3 || deporteNuevo.length > 100) {
        aviso(
          "El nombre del deporte debe tener entre 3 y 100 caracteres.",
          "error"
        );
        return;
      }

      solicitud.deporteNuevo = deporteNuevo;
    }

    let listo = false;

    await intentar(async () => {
      await api.post("/api/actividades", solicitud);
      listo = true;
    });

    if (listo) {
      aviso("Actividad registrada correctamente.");
      await actividades();
    }
  });

  // ----------------------------------------------------------
  // EDICIÓN DE ACTIVIDADES EXISTENTES
  // ----------------------------------------------------------

  $("#contenido tbody").addEventListener("click", async (e) => {
    const boton = e.target.closest("button[data-guardar]");
    if (!boton) return;

    const fila = boton.closest("tr");

    const actividad = lista.find(
      (a) => a.id === Number(fila.dataset.id)
    );

    if (!actividad) return;

    const coach = $(".coach", fila).value;
    const cupo = Number($(".cupo", fila).value);

    if (!Number.isInteger(cupo) || cupo < 1 || cupo > 500) {
      aviso("El cupo debe ser un número entero entre 1 y 500.", "error");
      return;
    }

    let listo = false;

    await intentar(async () => {
      await api.put(`/api/actividades/${actividad.id}`, {
        nombre: actividad.nombre,
        deporteId: actividad.deporteId,
        horario: actividad.horario,
        cupoMaximo: cupo,
        tiposDocumentoRequeridos:
          actividad.tiposDocumentoRequeridos,
        coachId: coach ? Number(coach) : null
      });

      listo = true;
    });

    if (listo) {
      aviso("Actividad actualizada correctamente.");
      await actividades();
    }
  });
}


// ============================================================
// DEPORTES AUTORIZADOS POR COACH
// ============================================================

async function deportesCoaches() {
  const [deportes, coaches] = await Promise.all([
    api.get("/api/deportes"),
    api.get("/api/deportes/coaches")
  ]);

  let coachSeleccionadoId = coaches.length
    ? String(coaches[0].coachId)
    : "";

  mostrar(`
    <h2>Deportes por coach</h2>

    <p class="vacio">
      Selecciona un profesor para consultar y modificar los deportes
      que está autorizado a impartir.
      Puedes agregar o retirar varios deportes antes de guardar.
    </p>

    ${
      coaches.length
        ? `
          <section class="tarjeta">
            <label for="seleccionar-coach">
              Seleccionar profesor
            </label>

            <select id="seleccionar-coach">
              ${coaches.map((c) => `
                <option value="${c.coachId}">
                  ${esc(c.coach)}
                </option>
              `).join("")}
            </select>

            <div id="editor-deportes"></div>
          </section>
        `
        : `
          <p class="vacio">
            No hay coaches activos registrados.
            Primero registra un usuario con rol Coach en Usuarios y roles.
          </p>
        `
    }
  `);

  if (!coaches.length) return;

  const selector = $("#seleccionar-coach");
  const editor = $("#editor-deportes");

  function obtenerCoachSeleccionado() {
    return coaches.find(
      (c) => String(c.coachId) === coachSeleccionadoId
    );
  }

  function dibujarEditor() {
    const coach = obtenerCoachSeleccionado();

    if (!coach) {
      editor.innerHTML = '<p class="vacio">Selecciona un coach.</p>';
      return;
    }

    const autorizados = new Set(
      coach.deportes.map((d) => d.id)
    );

    editor.innerHTML = `
      <h3>Deportes de ${esc(coach.coach)}</h3>

      <p class="vacio">
        Marca los deportes que este profesor puede impartir.
        Los cambios se aplicarán al presionar Guardar cambios.
      </p>

      <form id="form-autorizaciones">
       <details class="desplegable-deportes">
         <summary>Deportes disponibles</summary>
        <div class="fila-formulario">
          ${deportes.map((deporte) => `
            <label class="opcion">
              <input
                type="checkbox"
                name="deportes"
                value="${deporte.id}"
                ${autorizados.has(deporte.id) ? "checked" : ""}
              >
              ${esc(deporte.nombre)}
            </label>
          `).join("")}
        </div>
        </details>

        <p id="contador-deportes" class="vacio">
          ${autorizados.size} deportes autorizados actualmente.
        </p>

        <button type="submit">
          Guardar cambios
        </button>
      </form>
    `;

    const formulario = $("#form-autorizaciones");

    formulario.addEventListener("change", (e) => {
      if (e.target.name !== "deportes") return;

      const seleccionados = $$(
        'input[name="deportes"]:checked',
        formulario
      );

      $("#contador-deportes").textContent =
        `${seleccionados.length} deportes seleccionados.`;
    });

    formulario.addEventListener("submit", async (e) => {
      e.preventDefault();

      const seleccionados = new Set(
        $$('input[name="deportes"]:checked', formulario)
          .map((control) => Number(control.value))
      );

      const actuales = new Set(
        coach.deportes.map((d) => d.id)
      );

      const agregar = [...seleccionados].filter(
        (id) => !actuales.has(id)
      );

      const retirar = [...actuales].filter(
        (id) => !seleccionados.has(id)
      );

      if (!agregar.length && !retirar.length) {
        aviso("No hay cambios pendientes.");
        return;
      }

      let listo = false;

      await intentar(async () => {
        for (const deporteId of agregar) {
          await api.post(
            `/api/deportes/coaches/${coach.coachId}/autorizaciones`,
            { deporteId }
          );
        }

        for (const deporteId of retirar) {
          await api.borrar(
            `/api/deportes/coaches/${coach.coachId}/autorizaciones/${deporteId}`
          );
        }

        listo = true;
      });

      if (listo) {
        aviso("Autorizaciones actualizadas correctamente.");
      }

      await deportesCoaches();
    });
  }

  selector.addEventListener("change", () => {
    coachSeleccionadoId = selector.value;
    dibujarEditor();
  });

  dibujarEditor();
}


// ============================================================
// SECCIONES DEL ADMINISTRADOR
// ============================================================

export const secciones = [
  {
    id: "usuarios",
    titulo: "Usuarios y roles",
    mostrar: usuarios
  },
  {
    id: "bitacora",
    titulo: "Bitácora de accesos",
    mostrar: bitacora
  }
];

secciones.splice(
  1,
  0,
  {
    id: "actividades",
    titulo: "Actividades",
    mostrar: actividades
  },
  {
    id: "deportes-coaches",
    titulo: "Deportes por coach",
    mostrar: deportesCoaches
  }
);
