# The Court's figures themselves; what they share is in figures_court.py, which runs this file.


exec(compile(open(os.path.join(HERE, "figures_court_hell_knight.py")).read(), os.path.join(HERE, "figures_court_hell_knight.py"), "exec"), globals())   # hell_knight


exec(compile(open(os.path.join(HERE, "figures_court_pit_locust.py")).read(), "figures_court_pit_locust.py", "exec"), globals())   # pit_locust


exec(compile(open(os.path.join(HERE, "figures_court_fallen_saint.py")).read(), os.path.join(HERE, "figures_court_fallen_saint.py"), "exec"), globals())

COURT = {"hell-knight": hell_knight, "chain-fiend": chain_fiend, "pit-locust": pit_locust, "fallen-saint": fallen_saint}
RAGDOLL.update(COURT)
exec(compile(open(os.path.join(HERE, "figures_court_sorcerer.py")).read(), os.path.join(HERE, "figures_court_sorcerer.py"), "exec"), globals())   # the Sorcerer, made again
