// Copia o Cropper.js para wwwroot. Rodado por `npm run copy:assets`.
// O resultado e versionado: `dotnet run` precisa funcionar sem Node instalado.
import { copyFile, mkdir } from 'node:fs/promises';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const root = join(dirname(fileURLToPath(import.meta.url)), '..');
const from = (...parts) => join(root, 'node_modules', ...parts);
const to = (...parts) => join(root, 'wwwroot', ...parts);

await mkdir(to('js', 'vendor'), { recursive: true });
await mkdir(to('css', 'vendor'), { recursive: true });

// Cropper.js (MIT) recorta a foto do colaborador antes do envio. Script e folha de estilo
// proprios do Cropper; o comportamento da tela fica em wwwroot/js/recorte-foto.js.
await copyFile(from('cropperjs/dist/cropper.min.js'), to('js', 'vendor', 'cropper.min.js'));
await copyFile(from('cropperjs/dist/cropper.min.css'), to('css', 'vendor', 'cropper.min.css'));
console.log('js/vendor/cropper.min.js e css/vendor/cropper.min.css');
