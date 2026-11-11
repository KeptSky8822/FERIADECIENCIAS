p = 'Assets/Script/ScoreDataHandler.cs'
s = open(p, encoding='utf-8').read()
old = '        sharedPath = Path.Combine("\\\\" + hostIp + "\\\\RankingCompartido", "duel_leaderboard.json");'
new = '        sharedPath = @"\\\\" + hostIp + "\\\\RankingCompartido\\duel_leaderboard.json";'
if old in s:
    s2 = s.replace(old, new)
    open(p, 'w', encoding='utf-8').write(s2)
    print('replaced1')
else:
    # try different
    old2 = 'Path.Combine("\\\\" + hostIp + "\\\\RankingCompartido", "duel_leaderboard.json")'
    new2 = '"\\\\\\\\" + hostIp + "\\\\RankingCompartido\\duel_leaderboard.json"'
    if old2 in s:
        s2 = s.replace(old2, new2)
        open(p, 'w', encoding='utf-8').write(s2)
        print('replaced2')
    else:
        print('notfound')
        # print context
        for i,l in enumerate(s.splitlines()):
            if 'sharedPath' in l or 'RankingCompartido' in l:
                print(i, repr(l))
