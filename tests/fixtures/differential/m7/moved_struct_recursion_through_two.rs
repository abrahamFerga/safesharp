#![allow(unused, non_snake_case)]
#[derive(Default)]
struct Left { Tree: Option<Box<Tree>>, Name: Option<String> }
#[derive(Default)]
struct Right { Group: Option<Box<Group>>, Count: i32 }
#[derive(Default)]
struct Both { Left: Left, Right: Right }
struct Tree { Value: i32, Parts: Both }
struct Group { First: Left, More: Option<Vec<Tree>> }
fn Build(depth: i32, next: &mut i32) -> Left {
    if depth == 0 { return Left::default(); }
    let mut tree = Box::new(Tree { Value: *next, Parts: Both::default() });
    *next += 1;
    tree.Parts.Left = Build(depth - 1, next);
    if depth % 2 == 0 { tree.Parts.Right = Right { Group: Some(Box::new(Group { First: Build(depth - 1, next), More: None })), Count: depth }; }
    Left { Tree: Some(tree), Name: Some(format!("d{}", depth)) }
}
fn Sum(left: &Left) -> i32 { match &left.Tree { None => 0, Some(tree) => tree.Value + Sum(&tree.Parts.Left) + SumRight(&tree.Parts.Right) } }
fn SumRight(right: &Right) -> i32 { match &right.Group { None => 0, Some(group) => right.Count * 1000 + Sum(&group.First) } }
fn Turn(mut left: Left) -> Left {
    let Some(tree) = &mut left.Tree else { return left; };
    let mut parts = std::mem::take(&mut tree.Parts);
    if let Some(group) = &mut parts.Right.Group {
        let first = Turn(std::mem::take(&mut group.First));
        group.First = Turn(parts.Left);
        parts.Left = first;
    } else {
        parts.Left = Turn(parts.Left);
    }
    tree.Parts = parts;
    left
}
fn main() {
    let mut next = 1;
    let mut root = Build(5, &mut next);
    root = Turn(root);
    let tree = root.Tree.as_mut().unwrap();
    let right = std::mem::take(&mut tree.Parts.Left.Tree.as_mut().unwrap().Parts.Right);
    tree.Parts.Left = right.Group.unwrap().First;
    print!("{} {}\r\n", right.Count, Sum(&root));
}
