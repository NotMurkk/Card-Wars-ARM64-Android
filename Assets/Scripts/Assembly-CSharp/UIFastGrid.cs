using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class UIFastGrid : MonoBehaviour
{
	public enum Arrangement
	{
		Horizontal,
		Vertical
	}

	public delegate void FillItemCallback(GameObject item, object data);

	public delegate GameObject PrefabCallback(object data);

	public Arrangement arrangement;

	public int maxPerLine;

	public float cellWidth = 200f;

	public float cellHeight = 200f;

	private FillItemCallback fillItem;

	private int numItems;

	internal int BoundCount => isInitialized ? numItems : -1;

	internal void ReflowBoundItems()
	{
		// Reuse the filtered ordering and callbacks without querying a save again.
		if (deckViewport && isInitialized && isActiveAndEnabled)
			Initialize(itemData, getPrefab, fillItem);
	}

	private List<object> itemData;

	private PrefabCallback getPrefab;

	private UIPanel parentPanel;

	private UIDraggablePanel dragPanel;

	private SLOTUIAnchor uiAnchor;

	private bool deckViewport;

	private readonly HashSet<int> visibleSet = new HashSet<int>();

	private readonly List<int> keyList = new List<int>();

	private bool isInitialized;

	private bool needsUpdate;

	private Vector4 prevClipRange;

	private Dictionary<int, GameObject> itemsShowing = new Dictionary<int, GameObject>();

	private void OnEnable()
	{
		parentPanel = NGUITools.FindInParents<UIPanel>(base.gameObject);
		dragPanel = NGUITools.FindInParents<UIDraggablePanel>(base.gameObject);
		uiAnchor = dragPanel != null ? dragPanel.GetComponent<SLOTUIAnchor>() : null;
		deckViewport = ThorProfile.LocalPlay && GetComponentInParent<DeckManagerNavigation>() != null;
		isInitialized = false;
	}

	private void OnDisable()
	{
		StopAllCoroutines();
		itemsShowing.Clear();
		foreach (Transform item in base.gameObject.transform)
		{
			PoolManager.ReleaseLater(item.gameObject, 0.1f);
		}
	}

	private void CalculatePosition(int num, ref float x, ref float y)
	{
		x = 0f;
		y = 0f;
		if (arrangement == Arrangement.Horizontal)
		{
			if (maxPerLine == 0)
			{
				x = (float)num * cellWidth;
				y = 0f;
			}
			else
			{
				x = (float)(num % maxPerLine) * cellWidth;
				y = (float)(num / maxPerLine) * (0f - cellHeight);
			}
		}
		else if (maxPerLine == 0)
		{
			x = 0f;
			y = (float)num * (0f - cellHeight);
		}
		else
		{
			x = (float)(num / maxPerLine) * cellWidth;
			y = (float)(num % maxPerLine) * (0f - cellHeight);
		}
	}

	private int CalculateIndex(float x, float y)
	{
		if (arrangement == Arrangement.Horizontal)
		{
			if (maxPerLine == 0)
			{
				return Mathf.RoundToInt(x / cellWidth);
			}
			int num = Mathf.RoundToInt(y / (0f - cellHeight));
			return Mathf.RoundToInt(x / cellWidth) + num * maxPerLine;
		}
		if (maxPerLine == 0)
		{
			return Mathf.RoundToInt(y / (0f - cellHeight));
		}
		int num2 = Mathf.RoundToInt(x / cellWidth);
		return Mathf.RoundToInt(y / (0f - cellHeight)) + num2 * maxPerLine;
	}

	private void PrepareItem(GameObject itemObj, int num)
	{
		SQUtils.SetLayer(itemObj, base.gameObject.layer);
		float x = 0f;
		float y = 0f;
		CalculatePosition(num, ref x, ref y);
		itemObj.transform.localPosition = new Vector3(x, y, 0f);
		itemObj.GetComponent<Collider>().enabled = true;
		UIPanel component = itemObj.GetComponent<UIPanel>();
		if (component != null)
		{
			Object.Destroy(component);
		}
		UIDragPanelContents component2 = itemObj.GetComponent<UIDragPanelContents>();
		if (component2 != null)
		{
			component2.draggablePanel = dragPanel;
		}
	}

	public void ResetState()
	{
		StopAllCoroutines();
		List<int> list = new List<int>();
		foreach (KeyValuePair<int, GameObject> item in itemsShowing)
		{
			list.Add(item.Key);
		}
		foreach (int item2 in list)
		{
			PoolManager.Release(itemsShowing[item2]);
			itemsShowing.Remove(item2);
		}
		foreach (Transform item3 in base.gameObject.transform)
		{
			// Keep the old bounds out of this frame's replacement grid.
			if (deckViewport) item3.gameObject.SetActive(false);
			Object.Destroy(item3.gameObject);
		}
	}

	private static int LineCount(int count, int perLine)
	{
		// Keep the original one-line placeholder for an empty filter.
		return count > 0 && perLine > 0 ? 1 + (count - 1) / perLine : 1;
	}

	private void CreateDummyObjects(int maxNum)
	{
		int lines = deckViewport ? LineCount(maxNum, maxPerLine) : (maxPerLine > 0 ? maxNum / maxPerLine + 1 : 1);
		UIPlaceHolder uIPlaceHolder = NGUITools.AddChild<UIPlaceHolder>(base.gameObject);
		uIPlaceHolder.transform.localPosition = new Vector3(0f - cellWidth / 2f, cellHeight / 2f, 0f);
		float num = 0f;
		float num2 = 0f;
		if (arrangement == Arrangement.Horizontal)
		{
			if (maxPerLine == 0)
			{
				num = (float)maxNum * cellWidth;
				num2 = cellHeight;
			}
			else
			{
				num = (float)maxPerLine * cellWidth;
				num2 = lines * (0f - cellHeight);
			}
		}
		else if (maxPerLine == 0)
		{
			num = cellWidth;
			num2 = (float)maxNum * (0f - cellHeight);
		}
		else
		{
			num = lines * cellWidth;
			num2 = (float)maxPerLine * (0f - cellHeight);
		}
		num -= cellWidth / 2f;
		num2 += cellHeight / 2f;
		UIPlaceHolder uIPlaceHolder2 = NGUITools.AddChild<UIPlaceHolder>(base.gameObject);
		uIPlaceHolder2.transform.localPosition = new Vector3(num, num2, 0f);
	}

	private void Update()
	{
		if (isInitialized && parentPanel != null)
		{
			Vector4 clipRange = parentPanel.clipRange;
			Vector4 vector = prevClipRange;
			if (needsUpdate || !Mathf.Approximately(clipRange.w, vector.w) || !Mathf.Approximately(clipRange.x, vector.x) || !Mathf.Approximately(clipRange.y, vector.y) || !Mathf.Approximately(clipRange.z, vector.z))
			{
				prevClipRange = parentPanel.clipRange;
				StopAllCoroutines();
				StartCoroutine(FillGrid());
			}
		}
	}

	public void Initialize(List<object> items, PrefabCallback prefabCB, FillItemCallback fillCB)
	{
		ResetState();
		itemData = items;
		numItems = itemData.Count;
		fillItem = fillCB;
		getPrefab = prefabCB;
		CreateDummyObjects(numItems);
		if (dragPanel != null)
		{
			dragPanel.ResetPosition();
			dragPanel.UpdateScrollbars(true);
		}
		needsUpdate = true;
		isInitialized = true;
	}

	// Work in grid-local units, with one extra cell on each edge for scrolling.
	// Only visit visible rows and columns, even when the inventory has thousands of items.
	private static void CollectVisible(HashSet<int> result, int count, int limit, bool vertical,
		float width, float height, float cx, float cy, float clipWidth, float clipHeight)
	{
		if (count <= 0 || width <= 0f || height <= 0f) return;
		int perLine = limit > 0 ? limit : count;
		int lines = LineCount(count, perLine);
		int columns = vertical ? lines : perLine;
		int rows = vertical ? perLine : lines;
		int left = System.Math.Max(0, (int)System.Math.Ceiling((cx - clipWidth * 0.5f) / width) - 1);
		int right = System.Math.Min(columns - 1, (int)System.Math.Floor((cx + clipWidth * 0.5f) / width) + 1);
		int top = System.Math.Max(0, (int)System.Math.Ceiling((-cy - clipHeight * 0.5f) / height) - 1);
		int bottom = System.Math.Min(rows - 1, (int)System.Math.Floor((-cy + clipHeight * 0.5f) / height) + 1);
		for (int col = left; col <= right; col++)
		{
			for (int row = top; row <= bottom; row++)
			{
				int index = vertical ? col * perLine + row : row * perLine + col;
				if (index < count) result.Add(index);
			}
		}
	}

	private void CollectLegacyVisible(Vector4 clipRange)
	{
		Vector2 size = new Vector2(clipRange.z, clipRange.w);
		if (uiAnchor != null)
		{
			if (uiAnchor.syncClippingWidth)
			{
				size.x = (size.x - uiAnchor.syncClippingWidthOffset) / uiAnchor.syncClippingWidthScale;
			}
			if (uiAnchor.syncClippingHeight)
			{
				size.y = (size.y - uiAnchor.syncClippingHeightOffset) / uiAnchor.syncClippingHeightScale;
			}
		}
		Camera mCam = NGUITools.FindCameraForLayer(base.gameObject.layer);
		if (size.x == 0f)
		{
			size.x = ((!(mCam == null)) ? mCam.pixelWidth : Screen.width);
		}
		if (size.y == 0f)
		{
			size.y = ((!(mCam == null)) ? mCam.pixelHeight : Screen.height);
		}
		size *= 0.5f;
		size.x += cellWidth;
		size.y += cellHeight;
		Vector2 mMin = new Vector2(clipRange.x - size.x, clipRange.y - size.y);
		Vector2 mMax = new Vector2(clipRange.x + size.x, clipRange.y + size.y);
		for (int j = 0; j < numItems; j++)
		{
			float x = 0f;
			float y = 0f;
			CalculatePosition(j, ref x, ref y);
			if (x > mMin.x && y > mMin.y && x < mMax.x && y < mMax.y)
			{
				visibleSet.Add(j);
			}
		}
	}

	public IEnumerator FillGrid()
	{
		if (!isInitialized || parentPanel == null)
		{
			yield break;
		}
		needsUpdate = false;
		Vector4 clipRange = parentPanel.clipRange;
		visibleSet.Clear();
		if (deckViewport && clipRange.z > 0f && clipRange.w > 0f)
		{
			// The deck tables are direct children of their clip panels. Crafting
			// in particular has an offset origin, unlike the Add table.
			Vector3 origin = transform.localPosition;
			CollectVisible(visibleSet, numItems, maxPerLine, arrangement == Arrangement.Vertical,
				cellWidth, cellHeight, clipRange.x - origin.x, clipRange.y - origin.y, clipRange.z, clipRange.w);
		}
		else
		{
			CollectLegacyVisible(clipRange);
		}
		keyList.Clear();
		foreach (KeyValuePair<int, GameObject> entry in itemsShowing)
		{
			if (!visibleSet.Contains(entry.Key))
			{
				keyList.Add(entry.Key);
			}
		}
		foreach (int k in keyList)
		{
			PoolManager.Release(itemsShowing[k]);
			itemsShowing.Remove(k);
		}
		int pending = 0;
		float batchStart = Time.realtimeSinceStartup;
		foreach (int i in visibleSet)
		{
			if (!itemsShowing.ContainsKey(i))
			{
				GameObject itemObj = PoolManager.FetchChild(prefab: getPrefab(itemData[i]), parent: base.gameObject);
				PrepareItem(itemObj, i);
				if (fillItem != null)
				{
					fillItem(itemObj, itemData[i]);
				}
				itemsShowing.Add(i, itemObj);
				if (!deckViewport || ++pending >= 4 || Time.realtimeSinceStartup - batchStart >= 0.003f)
				{
					yield return null;
					pending = 0;
					batchStart = Time.realtimeSinceStartup;
				}
			}
		}
	}
}
