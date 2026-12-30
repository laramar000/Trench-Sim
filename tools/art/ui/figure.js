// The heavy infantry for the menu, lit by the candles at its feet: one hard light from low on the left, a thin cold edge from
// behind on the right, and nothing else. Runs in the page (Vite serves its modules); gives a PNG with a clear ground.
window.figure = async (unit, arms, W) => {
  const THREE = await import('/@id/three'), { GLTFLoader } = await import('/@id/three/examples/jsm/loaders/GLTFLoader.js');
  const { chestOf, loadOf, modelsOf } = await import('/src/anim/loadout.ts'), { regrip } = await import('/src/anim/regrip.ts');
  const entry = (await (await fetch('/assets/catalog.json')).json()).entries[`unit:${unit}`];
  const file = async (name) => {
    const root = (await new GLTFLoader().loadAsync(`/assets/${name}`)).scene;
    root.traverse((o) => {
      if (!o.isMesh) return;
      if (!o.name) o.name = o.parent?.name ?? '';
      const accent = o.name.startsWith('Accent') || o.parent?.name.startsWith('Accent');
      o.material = new THREE.MeshStandardMaterial({ map: o.material.map, color: accent ? 0x7a2018 : 0xffffff, roughness: 0.62, metalness: 0.15 });
      o.frustumCulled = false; o.castShadow = o.receiveShadow = true;
    });
    root.updateMatrixWorld(true);
    root.traverse((o) => { if (o.isSkinnedMesh) o.skeleton.update(); });
    const box = new THREE.Box3().setFromObject(root), size = box.getSize(new THREE.Vector3());
    root.userData.box = { minY: box.min.y, sizeY: size.y, sizeZ: size.z };
    return root;
  };
  const load = loadOf(entry.file, entry.height ?? 1.1, arms);
  let root = await file(load?.file ?? entry.file);
  if (load) {
    const armoury = new Map();
    for (const f of new Set(modelsOf(load).map(chestOf))) (await file(f)).traverse((o) => { if (o.isMesh) armoury.set(o.name, o); });
    root = regrip(root, load, 0, armoury);
    root.traverse((o) => { if (o.isMesh) o.castShadow = o.receiveShadow = true; });
  }
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true, preserveDrawingBuffer: true });
  renderer.setSize(W, W * 4 / 3, false); renderer.shadowMap.enabled = true;
  const scene = new THREE.Scene(), camera = new THREE.OrthographicCamera(-1, 1, 1, -1, -40, 40);
  scene.add(root); root.updateMatrixWorld(true);
  camera.position.set(1.7, 0.9, 4.6); camera.lookAt(0, 0, 0); camera.updateMatrixWorld();
  // Framed as the page's portraits are.
  const seen = new THREE.Box3(), v = new THREE.Vector3();
  root.traverse((o) => { if (o.isMesh) for (let i = 0; i < o.geometry.getAttribute('position').count; i++) seen.expandByPoint(o.getVertexPosition(i, v).applyMatrix4(o.matrixWorld).applyMatrix4(camera.matrixWorldInverse)); });
  const size = seen.getSize(new THREE.Vector3()), mid = seen.getCenter(new THREE.Vector3()), half = Math.max(size.y * 0.52, size.x * 0.52 * (4 / 3));
  camera.left = mid.x - half * 0.75; camera.right = mid.x + half * 0.75; camera.top = mid.y + half; camera.bottom = mid.y - half;
  camera.updateProjectionMatrix();
  // Lights are placed as the eye sees it: right, up, towards the eye.
  const heart = new THREE.Box3().setFromObject(root).getCenter(new THREE.Vector3());
  const lamp = (x, y, z, colour, power, shadow) => {
    const l = new THREE.DirectionalLight(colour, power), d = new THREE.Vector3(x, y, z).normalize().multiplyScalar(half * 6).transformDirection(camera.matrixWorld).multiplyScalar(half * 6);
    l.position.copy(heart).add(d); l.target.position.copy(heart); l.castShadow = shadow;
    if (shadow) { const c = l.shadow.camera; c.left = c.bottom = -half * 1.6; c.right = c.top = half * 1.6; c.near = 0.01; c.far = half * 14; l.shadow.mapSize.set(2048, 2048); l.shadow.bias = -0.002; l.shadow.normalBias = half * 0.01; }
    scene.add(l, l.target);
  };
  lamp(-0.8, -1.05, 0.42, 0xffffff, 6.5, true);
  lamp(1, 0.45, -0.95, 0xffffff, 3.4, true);
  scene.add(new THREE.AmbientLight(0xffffff, 0.12));
  renderer.render(scene, camera);
  return renderer.domElement.toDataURL('image/png');
};
