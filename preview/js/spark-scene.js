/**
 * Loads a real Spark scene file (*.sparkscene) into three.js objects.
 *
 * The file this reads is samples/CubeSample/Scenes/Sample.sparkscene — the same JSON the C#
 * SceneSerializer parses. No copy, no conversion step: change the scene file and the preview changes.
 *
 * Coordinate systems differ. Spark is left-handed with +Z forward (Matrix4x4.CreatePerspective);
 * three.js is right-handed with -Z forward. The conversion below mirrors Z: positions become
 * (x, y, -z) and Euler degrees become (-x, -y, z) in three's ZXY order.
 */

import * as THREE from "three";

const DEG = Math.PI / 180;

const BUILTIN_MESHES = {
  Cube: () => new THREE.BoxGeometry(1, 1, 1),
  Quad: () => new THREE.PlaneGeometry(1, 1).rotateX(-Math.PI / 2),
};

export function sparkPosition(transform) {
  const [x = 0, y = 0, z = 0] = transform?.position ?? [];
  return new THREE.Vector3(x, y, -z);
}

export function sparkEuler(transform) {
  const [x = 0, y = 0, z = 0] = transform?.rotation ?? [];
  return new THREE.Euler(-x * DEG, -y * DEG, z * DEG, "ZXY");
}

export function sparkScale(transform) {
  const [x = 1, y = 1, z = 1] = transform?.scale ?? [];
  return new THREE.Vector3(x, y, z);
}

/**
 * Builds the scene graph.
 *
 * @returns {{ group, entries, cameras, lights, renderers, warnings }}
 *   entries are { id, name, tag, active, depth, object3d, components, file } — one per scene object,
 *   in file order, which is what the hierarchy panel draws.
 */
export function buildSparkScene(sceneFile) {
  const group = new THREE.Group();
  group.name = sceneFile.name ?? "Scene";

  const warnings = [];
  const byId = new Map();
  const entries = [];
  const cameras = [];
  const lights = [];
  const renderers = [];

  for (const file of sceneFile.objects ?? []) {
    const holder = new THREE.Object3D();
    holder.name = file.name;
    holder.position.copy(sparkPosition(file.transform));
    holder.rotation.copy(sparkEuler(file.transform));
    holder.scale.copy(sparkScale(file.transform));
    holder.visible = file.active !== false;

    const entry = {
      id: file.id,
      name: file.name,
      tag: file.tag ?? "Untagged",
      layer: file.layer ?? 0,
      active: file.active !== false,
      parentId: file.parent ?? 0,
      object3d: holder,
      components: [],
      file,
    };

    for (const component of file.components ?? []) {
      const built = buildComponent(component, entry, warnings);
      if (built) {
        entry.components.push({ type: component.type, properties: component.properties ?? {}, instance: built });
        if (built.isCamera) cameras.push({ entry, camera: built });
        if (built.isLight) lights.push({ entry, light: built });
        if (built.isMeshRenderer) renderers.push({ entry, renderer: built });
      }
    }

    byId.set(file.id, { file, entry });
    entries.push(entry);
  }

  // Second pass for the hierarchy, exactly as SceneSerializer does: after every object exists, so the
  // order objects appear in the file cannot matter.
  for (const { file, entry } of byId.values()) {
    const parent = file.parent ? byId.get(file.parent) : null;
    if (parent) parent.entry.object3d.add(entry.object3d);
    else group.add(entry.object3d);
  }

  for (const entry of entries) entry.depth = depthOf(entry, byId);

  return { group, entries, cameras, lights, renderers, warnings };
}

function depthOf(entry, byId) {
  let depth = 0;
  let current = entry;
  while (current?.parentId) {
    const parent = byId.get(current.parentId);
    if (!parent) break;
    depth += 1;
    current = parent.entry;
  }
  return depth;
}

function buildComponent(component, entry, warnings) {
  const props = component.properties ?? {};

  switch (component.type) {
    case "Camera": {
      const camera = new THREE.PerspectiveCamera(
        props.FieldOfView ?? 60,
        16 / 9,
        props.NearClipPlane ?? 0.1,
        props.FarClipPlane ?? 1000,
      );
      camera.background = new THREE.Color(props.BackgroundColor ?? "#181A20");
      camera.isCamera = true;
      camera.userData.spark = { entry, type: "Camera", props };
      entry.object3d.add(camera);
      return camera;
    }

    case "Light": {
      const color = new THREE.Color(props.Color ?? "#FFFFFF");
      const intensity = props.Intensity ?? 1;
      let light;

      switch (props.Type ?? "Directional") {
        case "Point":
          light = new THREE.PointLight(color, intensity * 12, props.Range ?? 10);
          break;
        case "Spot":
          light = new THREE.SpotLight(color, intensity * 14, props.Range ?? 10);
          break;
        default:
          light = new THREE.DirectionalLight(color, intensity * 1.9);
          light.target.position.set(0, 0, 0);
          break;
      }

      light.isLight = true;
      light.castShadow = props.CastsShadows !== false;
      light.userData.spark = { entry, type: "Light", props };

      if (light.isDirectionalLight) {
        light.position.set(6, 10, -6);
        light.shadow.camera.left = -14;
        light.shadow.camera.right = 14;
        light.shadow.camera.top = 14;
        light.shadow.camera.bottom = -14;
        light.shadow.camera.near = 0.5;
        light.shadow.camera.far = 44;
        light.shadow.bias = -0.0012;
      }

      entry.object3d.add(light);
      if (light.target) entry.object3d.add(light.target);
      return light;
    }

    case "MeshRenderer": {
      const meshName = props.mesh ?? "";
      const factory = BUILTIN_MESHES[meshName];
      if (!factory) {
        if (meshName) warnings.push(`Unknown built-in mesh '${meshName}' on '${entry.name}'; asset import lands in M4.`);
        return null;
      }

      const material = new THREE.MeshStandardMaterial({
        color: new THREE.Color(props.albedo ?? "#FFFFFF"),
        roughness: 0.62,
        metalness: 0.06,
      });

      const mesh = new THREE.Mesh(factory(), material);
      mesh.castShadow = props.CastsShadows !== false;
      mesh.receiveShadow = props.ReceivesShadows !== false;
      mesh.isMeshRenderer = true;
      mesh.userData.spark = { entry, type: "MeshRenderer", props };
      entry.object3d.add(mesh);
      return mesh;
    }

    default:
      warnings.push(`Unknown component type '${component.type}' on '${entry.name}'; skipped.`);
      return null;
  }
}

/** Extra content the preview can spawn so quality differences are actually visible. */
export function buildStressContent(count) {
  const group = new THREE.Group();
  group.name = "PreviewStress";

  const geometry = new THREE.BoxGeometry(1, 1, 1);
  const material = new THREE.MeshStandardMaterial({ color: 0x8d7bd6, roughness: 0.55, metalness: 0.15 });

  const mesh = new THREE.InstancedMesh(geometry, material, Math.max(1, count));
  mesh.castShadow = true;
  mesh.receiveShadow = true;
  mesh.count = count;
  mesh.frustumCulled = false;

  const dummy = new THREE.Object3D();
  const positions = [];
  for (let i = 0; i < count; i += 1) {
    const ring = Math.floor(i / 12);
    const angle = (i % 12) * ((Math.PI * 2) / 12) + ring * 0.26;
    const radius = 4 + ring * 1.9;
    const position = new THREE.Vector3(Math.cos(angle) * radius, 0.35 + (i % 5) * 0.22, Math.sin(angle) * radius);
    positions.push(position);

    dummy.position.copy(position);
    dummy.rotation.set(0.2, angle, 0.1);
    dummy.scale.setScalar(0.35 + (i % 4) * 0.12);
    dummy.updateMatrix();
    mesh.setMatrixAt(i, dummy.matrix);
  }

  mesh.instanceMatrix.needsUpdate = true;
  mesh.userData.positions = positions;
  group.add(mesh);
  return { group, mesh, positions };
}

export function buildParticles(budget) {
  const group = new THREE.Group();
  group.name = "PreviewParticles";
  if (budget <= 0) return { group, points: null };

  const count = Math.max(1, Math.min(budget, 60000));
  const positions = new Float32Array(count * 3);
  for (let i = 0; i < count; i += 1) {
    const radius = 3 + Math.random() * 16;
    const angle = Math.random() * Math.PI * 2;
    positions[i * 3] = Math.cos(angle) * radius;
    positions[i * 3 + 1] = Math.random() * 9;
    positions[i * 3 + 2] = Math.sin(angle) * radius;
  }

  const geometry = new THREE.BufferGeometry();
  geometry.setAttribute("position", new THREE.BufferAttribute(positions, 3));

  const material = new THREE.PointsMaterial({
    color: 0xe28d3e, size: 0.05, sizeAttenuation: true, transparent: true, opacity: 0.85, depthWrite: false,
  });

  const points = new THREE.Points(geometry, material);
  group.add(points);
  return { group, points };
}
