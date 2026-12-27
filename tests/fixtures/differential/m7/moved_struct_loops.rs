#![allow(unused, non_snake_case)]
struct Node { Value: i32 }
#[derive(Default)]
struct State { Node: Option<Box<Node>>, Step: i32 }
impl State {
    fn Next(&mut self) {
        self.Step += 1;
        match &mut self.Node { None => self.Node = Some(Box::new(Node { Value: self.Step })), Some(node) => node.Value += self.Step }
    }
    fn Value(&self) -> i32 { self.Node.as_ref().map_or(-1, |n| n.Value) }
}
fn Make(i: i32) -> State { State { Node: if i % 4 == 0 { None } else { Some(Box::new(Node { Value: i })) }, Step: i } }
fn Advance(mut state: State) -> State { state.Next(); state }
fn Use(state: State) -> i32 { state.Value() }
fn Find(limit: i32) -> i32 {
    let mut i = -1;
    loop {
        i += 1;
        let state = Make(i);
        if state.Value() < 0 { continue; }
        let mut moved = state;
        moved.Next();
        if moved.Value() > limit { return moved.Value() * 10 + i; }
    }
}
fn main() {
    let mut current = Make(1);
    for i in 0..4 { current = Advance(current); }
    let mut best = State::default();
    for i in 0..10 {
        let state = Make(i * 7 % 10);
        if state.Value() == 3 { continue; }
        if state.Value() > best.Value() { best = state; }
        if i == 8 { break; }
    }
    print!("{} {}\r\n", best.Value(), Find(9));
    let mut result = 0;
    loop { current.Next(); if current.Step > 9 { result = Use(current); break; } }
    current = Make(2);
    loop {
        let node = current.Node;
        current.Node = None;
        current.Next();
        if node.is_none() { break; }
        result += node.unwrap().Value;
        if current.Step >= 6 { break; }
    }
    print!("{} {}\r\n", result, current.Value());
    for n in [5, 0, 6, 9, 7] {
        let mut outer = Make(n);
        if n == 0 { continue; }
        for k in 0..3 { let mut inner = outer; inner.Step += k; outer = inner; if k == n - 5 { break; } }
        if n == 9 { Use(outer); break; }
        print!("{} {}\r\n", outer.Step, outer.Value());
    }
}
