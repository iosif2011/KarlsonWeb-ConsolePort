using UnityEngine;

public class TextureScaling : MonoBehaviour
{
	private Vector3 _currentScale;

	public float size = 1f;

	private void Start()
	{
		Calculate();
	}

	private void Update()
	{
		Calculate();
	}

	private Mesh originalMesh;
	private Mesh instanceMesh;
	private MeshFilter meshFilter;

	public void Calculate()
	{
		if (_currentScale == transform.localScale) return;
		_currentScale = transform.localScale;
		if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
		if (meshFilter == null || meshFilter.sharedMesh == null) return;
		if (instanceMesh == null)
		{
			originalMesh = meshFilter.sharedMesh;
			if (originalMesh.uv.Length < 24) return;
			instanceMesh = Instantiate(originalMesh);
			instanceMesh.name = "Cube Instance";
			instanceMesh.hideFlags = HideFlags.HideAndDontSave;
			meshFilter.sharedMesh = instanceMesh;
		}
		var uv = instanceMesh.uv;
		if (uv.Length < 24) return;
		instanceMesh.uv = SetupUvMap(uv);
		var renderer = GetComponent<Renderer>();
		var material = renderer == null ? null : renderer.sharedMaterial;
		if (material != null && material.mainTexture != null)
			material.mainTexture.wrapMode = TextureWrapMode.Repeat;
	}

	private void OnDisable()
	{
		if (meshFilter != null && meshFilter.sharedMesh == instanceMesh)
			meshFilter.sharedMesh = originalMesh;
		if (instanceMesh != null)
		{
			if (Application.isPlaying) Destroy(instanceMesh);
			else DestroyImmediate(instanceMesh);
		}
		instanceMesh = null;
		originalMesh = null;
		_currentScale = Vector3.zero;
	}

	private Vector2[] SetupUvMap(Vector2[] meshUVs)
	{
		float x = _currentScale.x * size;
		float num = _currentScale.z * size;
		float y = _currentScale.y * size;
		meshUVs[2] = new Vector2(0f, y);
		meshUVs[3] = new Vector2(x, y);
		meshUVs[0] = new Vector2(0f, 0f);
		meshUVs[1] = new Vector2(x, 0f);
		meshUVs[7] = new Vector2(0f, 0f);
		meshUVs[6] = new Vector2(x, 0f);
		meshUVs[11] = new Vector2(0f, y);
		meshUVs[10] = new Vector2(x, y);
		meshUVs[19] = new Vector2(num, 0f);
		meshUVs[17] = new Vector2(0f, y);
		meshUVs[16] = new Vector2(0f, 0f);
		meshUVs[18] = new Vector2(num, y);
		meshUVs[23] = new Vector2(num, 0f);
		meshUVs[21] = new Vector2(0f, y);
		meshUVs[20] = new Vector2(0f, 0f);
		meshUVs[22] = new Vector2(num, y);
		meshUVs[4] = new Vector2(x, 0f);
		meshUVs[5] = new Vector2(0f, 0f);
		meshUVs[8] = new Vector2(x, num);
		meshUVs[9] = new Vector2(0f, num);
		meshUVs[13] = new Vector2(x, 0f);
		meshUVs[14] = new Vector2(0f, 0f);
		meshUVs[12] = new Vector2(x, num);
		meshUVs[15] = new Vector2(0f, num);
		return meshUVs;
	}

}
