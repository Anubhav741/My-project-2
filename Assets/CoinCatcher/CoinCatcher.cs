using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public class CoinCatcher : MonoBehaviour
{
    enum DropKind { Coin, GoldenCoin, Bomb, ExtraTime }

    class Drop
    {
        public GameObject go;
        public DropKind kind;
    }
    readonly List<Drop> drops = new List<Drop>();
    [SerializeField] GameObject coinPrefab;
    [SerializeField] GameObject goldenCoinPrefab;
    [SerializeField] GameObject extraTimePrefab;
    [SerializeField] AudioClip coinChime;
    [SerializeField] AudioClip goldenCoinChime;
    [SerializeField] AudioClip bombHit;
    [SerializeField] AudioClip countdownTick;
    AudioSource soundEffects;
    Transform basket;
    UnityEngine.UI.Text scoreText, bestScoreText, messageText;
    Sprite square, circle;
    const float RoundDurationSeconds = 180f;
    const float ExtraTimeSeconds = 10f;
    const string BestScoreKey = "CoinCatcher.BestScore";
    float spawnTimer, elapsed, bonusSeconds;
    int score, bestScore, lives = 3;
    bool gameOver, started;

    void Start()
    {
        Camera cam = Camera.main;
        cam.orthographic = true; cam.orthographicSize = 5.5f;
        cam.backgroundColor = new Color(0.30f, 0.48f, 0.64f);
        square = MakeSprite(false); circle = MakeSprite(true);
        MakeRect("Ground", new Vector3(0,-4.7f,0), new Vector3(cam.orthographicSize * cam.aspect * 2f + 1f,.18f,1), new Color(.82f,.73f,.56f));
        var b = MakeRect("Basket", new Vector3(0,-4.1f,0), new Vector3(1.55f,.5f,1), new Color(.67f,.37f,.19f));
        basket = b.transform;
        MakeRect("Basket Rim", new Vector3(0,.48f,0), new Vector3(1.05f,.2f,1), new Color(.88f,.62f,.35f)).transform.SetParent(basket,false);
        soundEffects = gameObject.AddComponent<AudioSource>();
        soundEffects.playOnAwake = false;
        bestScore = PlayerPrefs.GetInt(BestScoreKey);
        CreateUI(); UpdateUI();
    }
    Sprite MakeSprite(bool round)
    {
        int n=64; var t = new Texture2D(n,n,TextureFormat.RGBA32,false); t.filterMode=FilterMode.Bilinear;
        for(int y=0;y<n;y++) for(int x=0;x<n;x++) { float dx=x-(n-1)/2f, dy=y-(n-1)/2f; t.SetPixel(x,y, !round || dx*dx+dy*dy<30*30 ? Color.white : Color.clear); }
        t.Apply(); return Sprite.Create(t,new Rect(0,0,n,n),new Vector2(.5f,.5f),64);
    }
    GameObject MakeRect(string name, Vector3 pos, Vector3 scale, Color color, bool round=false)
    {
        var go=new GameObject(name); go.transform.position=pos; go.transform.localScale=scale;
        var sr=go.AddComponent<SpriteRenderer>(); sr.sprite=round?circle:square; sr.color=color; return go;
    }
    void CreateUI()
    {
        var canvas=new GameObject("HUD",typeof(Canvas),typeof(UnityEngine.UI.CanvasScaler),typeof(UnityEngine.UI.GraphicRaycaster));
        canvas.GetComponent<Canvas>().renderMode=RenderMode.ScreenSpaceOverlay;
        var scaler=canvas.GetComponent<UnityEngine.UI.CanvasScaler>(); scaler.uiScaleMode=UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution=new Vector2(1920,1080);
        scoreText=Text(canvas.transform,"Score",new Vector2(0,1),new Vector2(35,-30),new Vector2(700,100),42,TextAnchor.UpperLeft);
        bestScoreText = Text(canvas.transform, "Best Score", new Vector2(1, 1),
            new Vector2(-35, -30), new Vector2(450, 100), 42, TextAnchor.UpperRight);
        messageText=Text(canvas.transform,"Message",new Vector2(.5f,.5f),Vector2.zero,new Vector2(1100,300),58,TextAnchor.MiddleCenter);
        messageText.text="Press to start";
    }
    UnityEngine.UI.Text Text(Transform parent,string name,Vector2 anchor,Vector2 pos,Vector2 size,int fontSize,TextAnchor alignment)
    {
        var go=new GameObject(name,typeof(RectTransform),typeof(UnityEngine.UI.Text)); go.transform.SetParent(parent,false);
        var rt=go.GetComponent<RectTransform>(); rt.anchorMin=rt.anchorMax=anchor; rt.pivot=anchor; rt.anchoredPosition=pos; rt.sizeDelta=size;
        var text=go.GetComponent<UnityEngine.UI.Text>(); text.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); text.fontSize=fontSize; text.alignment=alignment; text.color=Color.white; text.raycastTarget=false; return text;
    }
    float FallSpeed => 5f + 1.25f * Mathf.Min(4, Mathf.FloorToInt(elapsed / 60f));
    int SecondsRemaining => Mathf.CeilToInt(Mathf.Max(0f, RoundDurationSeconds + bonusSeconds - elapsed));

    void UpdateUI()
    {
        int secondsLeft = SecondsRemaining;
        scoreText.text =
            $"SCORE  {score}     LIVES  {lives}     TIME  {secondsLeft / 60}:{secondsLeft % 60:00}";
        bestScoreText.text = $"BEST  {bestScore}";
    }

    void EndGame()
    {
        gameOver = true;
        PlayerPrefs.Save();
        messageText.text =
            $"GAME OVER\n<size=40>Score: {score}</size>\n<size=32>Press R to play again</size>";
    }

    void Update()
    {
        var k=Keyboard.current;
        if(!started) { if((k != null && k.anyKey.wasPressedThisFrame) || (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) || (Touchscreen.current != null && Touchscreen.current.primaryTouch.press.wasPressedThisFrame)) { started=true; messageText.text=""; } return; }
        if(gameOver) { if(k!=null && k.rKey.wasPressedThisFrame) Restart(); return; }
        int previousSeconds = SecondsRemaining;
        elapsed += Time.deltaTime;
        int secondsLeft = SecondsRemaining;

        if (secondsLeft != previousSeconds)
        {
            UpdateUI();
            if (secondsLeft > 0 && secondsLeft <= 10)
                soundEffects.PlayOneShot(countdownTick);
        }

        if (secondsLeft == 0)
        {
            EndGame();
            return;
        }

        float direction=0; if(k!=null) { if(k.leftArrowKey.isPressed || k.aKey.isPressed) direction--; if(k.rightArrowKey.isPressed || k.dKey.isPressed) direction++; }
        float halfWidth=Camera.main.orthographicSize*Camera.main.aspect; var p=basket.position; p.x=Mathf.Clamp(p.x+direction*8f*Time.deltaTime,-halfWidth+.8f,halfWidth-.8f); basket.position=p;
        spawnTimer-=Time.deltaTime;
        if(spawnTimer<=0) { Spawn(halfWidth); spawnTimer=.5f; }
        float fallDistance = FallSpeed * Time.deltaTime;
        for(int i=drops.Count-1;i>=0;i--)
        {
            var d = drops[i];
            Vector3 previousPosition = d.go.transform.position;
            Vector3 pos = previousPosition + Vector3.down * fallDistance;
            d.go.transform.position = pos;

            if (pos.y < -3.85f && previousPosition.y > -4.55f &&
                Mathf.Abs(pos.x - basket.position.x) < .95f)
            {
                CatchDrop(d.kind);

                Destroy(d.go);
                drops.RemoveAt(i);
                UpdateUI();

                if (lives <= 0)
                {
                    EndGame();
                    break;
                }
            }
            else if(pos.y < -5.4f) { Destroy(d.go); drops.RemoveAt(i); }
        }
    }
    void Spawn(float halfWidth)
    {
        float roll = Random.value;
        float x = Random.Range(-halfWidth + .5f, halfWidth - .5f);
        Vector3 position = new Vector3(x, 6f, 0f);

        DropKind kind;
        GameObject drop;
        if (roll < .25f)
        {
            kind = DropKind.Bomb;
            drop = MakeRect("Bomb", position, Vector3.one * .62f, new Color(.95f, .28f, .34f), true);
        }
        else if (roll < .35f)
        {
            kind = DropKind.GoldenCoin;
            drop = Instantiate(goldenCoinPrefab, position, Quaternion.identity);
        }
        else if (roll < .40f)
        {
            kind = DropKind.ExtraTime;
            drop = Instantiate(extraTimePrefab, position, Quaternion.identity);
        }
        else
        {
            kind = DropKind.Coin;
            drop = Instantiate(coinPrefab, position, Quaternion.identity);
        }

        drops.Add(new Drop { go = drop, kind = kind });
    }

    void CatchDrop(DropKind kind)
    {
        switch (kind)
        {
            case DropKind.Bomb:
                lives--;
                soundEffects.PlayOneShot(bombHit);
                break;
            case DropKind.GoldenCoin:
                score += 5;
                soundEffects.PlayOneShot(goldenCoinChime);
                break;
            case DropKind.Coin:
                score++;
                soundEffects.PlayOneShot(coinChime);
                break;
            case DropKind.ExtraTime:
                bonusSeconds += ExtraTimeSeconds;
                break;
        }

        if (score > bestScore)
        {
            bestScore = score;
            PlayerPrefs.SetInt(BestScoreKey, bestScore);
        }
    }
    void Restart()
    {
        foreach (var drop in drops)
            Destroy(drop.go);
        drops.Clear();

        score = 0;
        lives = 3;
        elapsed = 0f;
        bonusSeconds = 0f;
        spawnTimer = 0f;
        gameOver = false;
        basket.position = new Vector3(0, -4.1f, 0);
        messageText.text = "";
        UpdateUI();
    }
}
