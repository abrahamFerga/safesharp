#![allow(unused, non_snake_case)]
struct Node { Value: i32, Next: Option<Box<Node>> }
fn Take(slot: &mut Option<Box<Node>>) -> Option<Box<Node>> { slot.take() }
fn Run() -> i32 {
    let mut heads: Box<[Option<Box<Node>>]> = (0..3).map(|_| None).collect();
    for i in 0..heads.len() {
        for k in 0..=i {
            heads[i] = Some(Box::new(Node { Value: k as i32, Next: Take(&mut heads[i]) }));
        }
    }
    let mut total = 0;
    for i in 0..heads.len() {
        let mut n = &heads[i];
        while let Some(node) = n {
            total += node.Value + 1;
            n = &node.Next;
        }
    }
    return total;
}
fn main() { std::process::exit(Run()); }
