using System.Collections.Generic;
using UnityEngine;

// Lightweight grid A* used by AI worms to route toward food while avoiding nearby worm bodies.
public static class GridAStar
{
    public static Vector3 NextWaypoint(Vector3 start, Vector3 goal, float arenaRadius, List<WormAgent> worms, WormAgent self, float cellSize = 3f)
    {
        int size = Mathf.CeilToInt((arenaRadius * 2f) / cellSize) + 1;
        Vector2Int ToCell(Vector3 p) => new Vector2Int(Mathf.Clamp(Mathf.RoundToInt((p.x + arenaRadius) / cellSize), 0, size - 1), Mathf.Clamp(Mathf.RoundToInt((p.z + arenaRadius) / cellSize), 0, size - 1));
        Vector3 ToWorld(Vector2Int c) => new Vector3(c.x * cellSize - arenaRadius, start.y, c.y * cellSize - arenaRadius);
        Vector2Int s = ToCell(start), g = ToCell(goal);
        var open = new List<Vector2Int> { s };
        var came = new Dictionary<Vector2Int, Vector2Int>();
        var gScore = new Dictionary<Vector2Int, float> { [s] = 0f };
        var fScore = new Dictionary<Vector2Int, float> { [s] = Mathf.Abs(g.x-s.x)+Mathf.Abs(g.y-s.y) };
        var closed = new HashSet<Vector2Int>();
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };
        int iterations = 0;
        while (open.Count > 0 && iterations++ < 500)
        {
            int best = 0;
            for (int i=1;i<open.Count;i++) if (fScore.TryGetValue(open[i],out float fi) && fi < (fScore.ContainsKey(open[best]) ? fScore[open[best]] : float.MaxValue)) best=i;
            Vector2Int cur=open[best]; open.RemoveAt(best);
            if (cur == g)
            {
                while (came.TryGetValue(cur,out Vector2Int prev) && prev != s) cur=prev;
                return ToWorld(cur);
            }
            if (!closed.Add(cur)) continue;
            foreach (var d in dirs)
            {
                Vector2Int n=cur+d;
                if(n.x<0||n.y<0||n.x>=size||n.y>=size||closed.Contains(n)) continue;
                Vector3 wp=ToWorld(n);
                if(new Vector2(wp.x,wp.z).magnitude > arenaRadius-2f) continue;
                bool blocked=false;
                if(worms!=null) foreach(var w in worms)
                {
                    if(w==null||w==self||w.segments==null) continue;
                    // Avoid bodies, but allow moving through the broad area around a rival head to prevent deadlocks.
                    for(int j=1;j<w.segments.Count;j++) if(w.segments[j]!=null && Vector3.Distance(w.segments[j].position,wp)<1.35f){blocked=true;break;}
                    if(blocked) break;
                }
                if(blocked && n!=g) continue;
                float tentative=gScore[cur]+1f;
                if(tentative < (gScore.ContainsKey(n) ? gScore[n] : float.MaxValue))
                {
                    came[n]=cur; gScore[n]=tentative; fScore[n]=tentative+Mathf.Abs(g.x-n.x)+Mathf.Abs(g.y-n.y);
                    if(!open.Contains(n))open.Add(n);
                }
            }
        }
        return goal;
    }
}
