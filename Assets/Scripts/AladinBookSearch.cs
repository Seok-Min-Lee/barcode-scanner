using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// 알라딘 Open API(ItemSearch)를 호출해 도서 검색 결과를 콘솔에 출력하는 테스트 스크립트.
///
/// [사용 준비]
/// 1) 알라딘 회원가입 후 "TTB 사이트/블로그 등록관리" 메뉴에서 사이트/블로그 URL을 등록하고
///    승인을 받으면 TTBKey가 발급됨 (보통 1~2일 소요).
/// 2) 이 스크립트를 빈 GameObject에 붙이고, Inspector에서 Ttb Key와 Search Query를 입력.
/// 3) Play 모드로 실행하면 Start()에서 자동으로 검색을 1회 호출하고 결과를 Console에 출력함.
///    (버튼 등 UI에 연결하고 싶으면 SearchBooks(string query)를 외부에서 호출하면 됨)
///
/// [참고]
/// - 알라딘 API 일반 호출 한도는 하루 5,000회.
/// - 이 스크립트는 subInfo.packing(책 크기 mm) 필드는 요청하지 않음.
///   packing 필드는 알라딘 매뉴얼상 "별도 협의 후 제공" 항목이라 기본 키로는 안 나올 수 있으므로,
///   실제 서재 프로젝트에 크기 반영 전 별도로 알라딘에 문의해 확인 필요.
/// </summary>
public class AladinBookSearch : MonoBehaviour
{
    [Header("알라딘 API 설정")]
    [Tooltip("알라딘에서 발급받은 TTBKey")]
    [SerializeField] private string ttbKey = "YOUR_TTB_KEY";

    [Tooltip("검색어")]
    [SerializeField] private string searchQuery = "해리포터";

    [Tooltip("한 번에 가져올 결과 수 (최대 100)")]
    [SerializeField] private int maxResults = 10;

    private const string SearchUrl = "https://www.aladin.co.kr/ttb/api/ItemSearch.aspx";

    private void Start()
    {
        SearchBooks(searchQuery);
    }

    /// <summary>외부(버튼 등)에서 호출할 수 있는 검색 진입점.</summary>
    public void SearchBooks(string query)
    {
        StartCoroutine(SearchBooksCoroutine(query));
    }

    private IEnumerator SearchBooksCoroutine(string query)
    {
        if (string.IsNullOrEmpty(ttbKey) || ttbKey == "YOUR_TTB_KEY")
        {
            Debug.LogError("[AladinBookSearch] TTBKey가 설정되지 않았습니다. Inspector에서 Ttb Key를 입력하세요.");
            yield break;
        }

        string encodedQuery = UnityWebRequest.EscapeURL(query);
        string url = $"{SearchUrl}?ttbkey={ttbKey}&Query={encodedQuery}&QueryType=Title" +
                     $"&MaxResults={maxResults}&start=1&SearchTarget=Book&output=js&Version=20131101";

        Debug.Log(url);

        using (UnityWebRequest request = UnityWebRequest.Get(url))
        {
            yield return request.SendWebRequest();

#if UNITY_2020_1_OR_NEWER
            bool failed = request.result != UnityWebRequest.Result.Success;
#else
            bool failed = request.isNetworkError || request.isHttpError;
#endif
            if (failed)
            {
                Debug.LogError($"[AladinBookSearch] 요청 실패: {request.error}");
                yield break;
            }

            string json = request.downloadHandler.text;
            ParseAndLog(json);
        }
    }

    private void ParseAndLog(string json)
    {
        if (json.Contains("\"errorMessage\""))
        {
            Debug.LogError($"[AladinBookSearch] API 에러 응답: {json}");
            return;
        }

        AladinSearchResponse response;
        try
        {
            response = JsonUtility.FromJson<AladinSearchResponse>(json);
        }
        catch (Exception e)
        {
            Debug.LogError($"[AladinBookSearch] JSON 파싱 실패: {e.Message}\n원본: {json}");
            return;
        }

        if (response?.item == null || response.item.Length == 0)
        {
            Debug.Log("[AladinBookSearch] 검색 결과가 없습니다.");
            return;
        }

        StringBuilder sb = new StringBuilder();
        sb.AppendLine($"[AladinBookSearch] 총 {response.totalResults}건 중 {response.item.Length}건 표시");

        foreach (AladinItem book in response.item)
        {
            sb.AppendLine("----------------------------------------");
            sb.AppendLine($"제목: {book.title}");
            sb.AppendLine($"저자: {book.author}");
            sb.AppendLine($"출판사: {book.publisher}");
            sb.AppendLine($"출간일: {book.pubdate}");
            sb.AppendLine($"ISBN13: {book.isbn13}");
            sb.AppendLine($"정가: {book.pricestandard}원 / 판매가: {book.pricesales}원");
            sb.AppendLine($"표지 URL: {book.cover}");
        }

        Debug.Log(sb.ToString());
    }

    // ---- 알라딘 JSON 응답 구조 (JsonUtility 매핑용, 필드명은 실제 JSON 키와 대소문자까지 동일해야 함) ----

    [Serializable]
    private class AladinSearchResponse
    {
        public int totalResults;
        public int startIndex;
        public int itemsPerPage;
        public AladinItem[] item;
    }

    [Serializable]
    private class AladinItem
    {
        public string title;
        public string link;
        public string author;
        public string pubdate;
        public string description;
        public string isbn;
        public string isbn13;
        public int pricesales;
        public int pricestandard;
        public string mallType;
        public string cover;
        public string publisher;
        public int salesPoint;
    }
}