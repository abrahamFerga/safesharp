#![allow(unused, non_snake_case)]
struct Job { Size: i32, Next: Option<Box<Job>> }
struct Waiting { Job: Option<Box<Job>> }
struct Running { Job: Option<Box<Job>>, Steps: i32 }
struct Done { Total: i32 }
enum State { Waiting(Waiting), Running(Running), Done(Done) }
impl State {
    fn Total(&self) -> i32 { match self { State::Done(d) => d.Total, State::Running(r) => -r.Steps, State::Waiting(_) => -1 } }
}
fn done(total: i32) -> State { State::Done(Done { Total: total }) }
fn running(job: Option<Box<Job>>, steps: i32) -> State { State::Running(Running { Job: job, Steps: steps }) }
struct Worker { _state: State }
impl Worker {
    // Rust has no assignment that gives a place behind a reference its value back later, so the state is replaced first.
    fn Step(&mut self) -> bool {
        match std::mem::replace(&mut self._state, done(0)) {
            State::Waiting(waiting) => { self._state = running(waiting.Job, 0); true }
            State::Running(r) => {
                match r.Job { None => { self._state = done(r.Steps); } Some(job) => { self._state = running(job.Next, r.Steps * 10 + job.Size); } }
                true
            }
            State::Done(d) => { self._state = State::Done(d); false }
        }
    }
    fn Current(&self) -> Option<&Box<Job>> { match &self._state { State::Waiting(w) => w.Job.as_ref(), State::Running(r) => r.Job.as_ref(), _ => None } }
}
fn Jobs(count: i32) -> Option<Box<Job>> { let mut jobs = None; for i in (1..=count).rev() { jobs = Some(Box::new(Job { Size: i, Next: jobs })); } jobs }
fn main() {
    let mut worker = Worker { _state: State::Waiting(Waiting { Job: Jobs(3) }) };
    loop {
        print!("{} {}\r\n", worker._state.Total(), worker.Current().map_or(0, |j| j.Size));
        if !worker.Step() { break; }
    }
}
