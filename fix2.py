p = 'Assets/Script/ScoreDataHandler.cs'
s = open(p, encoding='utf-8').read()
old = '        sharedPath = Path.Combine("\\\\\\\\\\\\\\\\" + hostIp + "\\\\RankingCompartido", "duel_leaderboard.json");'
if old in s:
    s2 = s.replace(old, '        sharedPath = @"\\\\" + hostIp + "\\\\RankingCompartido\\\\duel_leaderboard.json";')
    open(p,'w',encoding='utf-8').write(s2)
    print('ok1')
else:
    # look for line
    for i,l in enumerate(s.splitlines()):
        if 'RankingCompartido' in l and 'sharedPath' in l:
            print('found', i, repr(l))
            break
    else:
        print('nope')
