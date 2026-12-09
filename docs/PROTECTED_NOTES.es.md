# Notas protegidas

Una nota protegida se cifra con AES-GCM usando una clave derivada de su contraseña mediante PBKDF2
SHA-256. Aldune no guarda la contraseña ni una copia utilizable de ella.

Mientras está bloqueada, el dock y Gestionar notas muestran únicamente `Nota protegida`, salvo que le pongas un **nombre visible**
(opcional, por nota: al protegerla o desde «Nombre visible…»). Ese nombre es un campo aparte, en claro, de una sola línea y hasta 60
caracteres; no sale del contenido y cualquiera que vea tu pantalla lo ve. Viaja por la sincronización (campo `protectedTitle` del
sobre, cifrado con la clave del perfil como las etiquetas), sin subir el formato 4: las versiones anteriores a la 1.8.0 de Windows y
a la 0.2.0 de Android lo ignoran y lo pierden si reenvían esa nota, así que conviene actualizar todos los dispositivos. Quitar la
protección lo borra. Al abrirla
se pide la contraseña; queda desbloqueada durante esa sesión de edición y vuelve a quedar bloqueada
al cerrarla.

## Historial local de versiones en Windows

A partir de la próxima versión 4.0 para Windows, desbloquea la nota y elige **Historial de versiones…** en su menú. Selecciona una fecha para leer el texto de ese momento. **Restaurar** guarda primero el texto actual, de modo que puedes deshacer la restauración desde el mismo historial.

Windows conserva en este dispositivo hasta 20 versiones cifradas con la contraseña de la nota. Durante la edición local guarda el texto que vas a reemplazar como máximo una vez cada cinco minutos. Al cerrar la nota también guarda el texto actual si difiere de la última versión. Al proteger una nota se empieza un historial nuevo. Quitar la protección o cambiar la contraseña borra las versiones protegidas.

Una nota protegida creada con una versión anterior empieza a acumular versiones cuando la editas o la cierras en esta versión. El historial es local a cada dispositivo. Android y Windows 3.5.1 no guardan versiones de las notas protegidas.

La protección forma parte del sobre de sincronización: el servidor y la carpeta compartida solo
reciben datos cifrados, y cada dispositivo debe introducir la contraseña para leer la nota. Las
versiones anteriores al formato de sincronización 3 rechazan el sobre para no reemplazar de forma
silenciosa una nota protegida.

La contraseña no se puede recuperar. Conviene probar primero con una nota de prueba y conservar la
contraseña en un gestor de contraseñas.
